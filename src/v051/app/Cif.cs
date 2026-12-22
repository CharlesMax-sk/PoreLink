using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace HoleWindows
{
    internal sealed class Conversion
    {
        public string converter = "PDBx/mmCIF to HOLE PDB 1", model;
        public int atoms, hetero_atoms, rounded_coordinates, omitted_aux_fields;
        public decimal max_rounding_angstrom;
        public bool hybrid36_serials;
        public Dictionary<string, string> chain_map = new Dictionary<string, string>();
    }

    // Only the coordinate category is projected. Never choose a model, alternate
    // conformation, assembly or biological orientation on behalf of the user.
    internal static class Cif
    {
        static readonly string[,] Errors = {
            {"未找到 _atom_site 原子坐标表，请选择 PDBx/mmCIF 文件。", "No _atom_site coordinate table. Select a PDBx/mmCIF file."},
            {"包含多个模型。请将每个模型单独保存为一个文件。", "Multiple models. Save each model in a separate file."},
            {"只能处理一个坐标块，请逐个保存结构。", "Multiple coordinate blocks. Save one structure per file."},
            {"表格列数不符或没有数据。", "Wrong number of columns or no data."},
            {"坐标表缺列或列名重复。", "Missing or duplicate columns in the atom table."},
            {"字段缺失或不能放入 PDB 固定列。", "Missing value or value does not fit the PDB columns."},
            {"坐标缺失、超出范围或格式错误。", "Missing, out-of-range or invalid Cartesian coordinate."},
            {"链过多，无法无歧义地转换成单字符链名。", "Too many chains for unique one-character PDB chain IDs."},
            {"文本引号或分号未闭合。", "Unterminated quoted or semicolon-delimited text."},
            {"超过原版 HOLE 的 1000000 个原子上限。", "The structure exceeds HOLE's limit of 1,000,000 atoms."},
            {"文件语法异常或缺少 data_ 标头。", "Malformed data or missing data_ header."},
            {"文件包含无效的文本编码。", "Invalid text encoding."}
        };

        internal static string ErrorText(string message)
        {
            for (int i = 0; i < Errors.GetLength(0); i++)
                message = message.Replace(Errors[i, 0], Errors[i, 1]);
            return message;
        }

        static InvalidDataException Error(int code, int line, string column = null)
        {
            return new InvalidDataException("mmCIF " + (line > 0 ? "L" + line + " " : "") +
                (column == null ? "" : column + " ") + Errors[code, 0]);
        }

        struct Word
        {
            public string Value;
            public int Line;
            public bool Quoted;
            public bool Is(string text) { return !Quoted && String.Equals(Value, text, StringComparison.OrdinalIgnoreCase); }
            public bool Starts(string text) { return !Quoted && Value.StartsWith(text, StringComparison.OrdinalIgnoreCase); }
            public bool Tag { get { return !Quoted && Value.Length > 0 && Value[0] == '_'; } }
            public bool Control
            {
                get
                {
                    if (Quoted || Value.Length == 0) return false;
                    switch (Char.ToLowerInvariant(Value[0]))
                    {
                        case '_': return true;
                        case 'l': return Is("loop_");
                        case 's': return Is("stop_") || Starts("save_");
                        case 'g': return Is("global_");
                        case 'd': return Starts("data_");
                        default: return false;
                    }
                }
            }
            public string Text { get { return Is(".") || Is("?") ? "" : Value; } }
        }

        // CIF loops run across lines. Quoted values can contain #, spaces or a
        // quote followed by a non-blank character. Text fields begin in column 1.
        static IEnumerable<Word> Words(TextReader reader, CancellationToken token)
        {
            string line;
            int num = 0;
            while ((line = reader.ReadLine()) != null)
            {
                num++;
                token.ThrowIfCancellationRequested();
                int pos = 0;
                if (line.Length > 0 && line[0] == ';')
                {
                    int first = num;
                    do
                    {
                        token.ThrowIfCancellationRequested();
                        line = reader.ReadLine();
                        if (line == null) throw Error(8, first);
                        num++;
                    } while (!line.StartsWith(";", StringComparison.Ordinal));
                    if (line.Length > 1 && !Char.IsWhiteSpace(line[1])) throw Error(10, num);
                    // Multiline metadata is deliberately not buffered. Such a
                    // value cannot serve as a PDB atom name or coordinate.
                    yield return new Word { Value = "\n", Quoted = true, Line = first };
                    pos = 1;
                }
                while (pos < line.Length)
                {
                    char c = line[pos];
                    if (Char.IsWhiteSpace(c)) { pos++; continue; }
                    if (c == '#') break;
                    bool quoted = c == '\'' || c == '"';
                    if (quoted) pos++;
                    int start = pos;
                    if (quoted)
                    {
                        while (pos < line.Length && (line[pos] != c ||
                            (pos + 1 < line.Length && !Char.IsWhiteSpace(line[pos+1])))) pos++;
                        if (pos == line.Length) throw Error(8, num);
                    }
                    else while (pos < line.Length && !Char.IsWhiteSpace(line[pos])) pos++;
                    yield return new Word { Value = line.Substring(start, pos - start), Line = num, Quoted = quoted };
                    if (quoted) pos++;
                }
            }
        }

        // Skip unrelated tables without retaining their contents. Read only a
        // single _atom_site table, in source order, with column names as keys.
        static void Parse(TextReader reader, Writer output, CancellationToken token)
        {
            bool block = false, found = false;
            var single = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int first = 0;
            using (var words = Words(reader, token).GetEnumerator())
            {
                bool more = words.MoveNext();
                while (more)
                {
                    Word w = words.Current;
                    if (w.Starts("data_"))
                    {
                        if (w.Value.Length == 5) throw Error(10, w.Line);
                        if (single.Count > 0) throw Error(2, w.Line);
                        block = true;
                        more = words.MoveNext();
                        continue;
                    }
                    if (!block) throw Error(10, w.Line);
                    if (w.Tag)
                    {
                        more = words.MoveNext();
                        if (!more || words.Current.Control) throw Error(10, w.Line);
                        if (w.Starts("_atom_site."))
                        {
                            if (found) throw Error(2, w.Line);
                            if (single.Count == 0) first = w.Line;
                            if (single.ContainsKey(w.Value)) throw Error(4, w.Line, w.Value);
                            single.Add(w.Value, words.Current.Text);
                        }
                        more = words.MoveNext();
                        continue;
                    }
                    if (!w.Is("loop_")) throw Error(10, w.Line);
                    var columns = new List<string>();
                    bool atoms = false;
                    while ((more = words.MoveNext()) && words.Current.Tag)
                    {
                        atoms |= words.Current.Starts("_atom_site.");
                        columns.Add(words.Current.Value);
                        if (columns.Count > 4096) throw Error(3, w.Line);
                    }
                    if (columns.Count == 0 || !more || words.Current.Control) throw Error(3, w.Line);
                    if (atoms)
                    {
                        if (found || single.Count > 0) throw Error(2, w.Line);
                        found = true;
                        output.SetColumns(columns, w.Line);
                    }
                    string[] fields = atoms ? new string[columns.Count] : null;
                    while (more && !words.Current.Control)
                    {
                        int row = words.Current.Line;
                        for (int i = 0; i < columns.Count; i++)
                        {
                            if (!more || words.Current.Control) throw Error(3, row);
                            if (atoms) fields[i] = words.Current.Text;
                            more = words.MoveNext();
                        }
                        if (atoms) output.Write(fields, row);
                    }
                    if (more && words.Current.Is("stop_")) more = words.MoveNext();
                }
            }
            if (single.Count > 0)
            {
                output.SetColumns(new List<string>(single.Keys), first);
                output.Write(new List<string>(single.Values).ToArray(), first);
            }
            else if (!found) throw Error(0, 0);
        }

        internal static Conversion ConvertFile(string source, string destination, CancellationToken token)
        {
            var conversion = new Conversion();
            try
            {
                Files.Atomic(destination, delegate(Stream stream)
                {
                    using (var reader = new StreamReader(source, new UTF8Encoding(false, true), true))
                    using (var output = new StreamWriter(stream, Encoding.ASCII, 65536, true) { NewLine = "\n" })
                    {
                        Parse(reader, new Writer(output, conversion, token), token);
                        output.WriteLine("END");
                    }
                });
            }
            catch (DecoderFallbackException) { throw Error(11, 0); }
            return conversion;
        }

        sealed class Writer
        {
            const string Chains = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
            readonly TextWriter file;
            readonly Conversion info;
            readonly CancellationToken token;
            readonly HashSet<string> assigned = new HashSet<string>(StringComparer.Ordinal);
            readonly Dictionary<string, int> indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string[] fields;
            int line;
            public Writer(TextWriter output, Conversion conversion, CancellationToken cancel)
            {
                file = output;
                info = conversion;
                token = cancel;
            }

            public void SetColumns(List<string> names, int row)
            {
                for (int i = 0; i < names.Count; i++)
                {
                    if (!names[i].StartsWith("_atom_site.", StringComparison.OrdinalIgnoreCase)) throw Error(4, row);
                    string key = names[i].Substring("_atom_site.".Length);
                    if (indices.ContainsKey(key)) throw Error(4, row, key);
                    indices.Add(key, i);
                }
                foreach (string required in new []{"Cartn_x","Cartn_y","Cartn_z"})
                    if (!indices.ContainsKey(required)) throw Error(4, row, required);
            }

            string Get(string name, string fallback = null)
            {
                int i;
                string value = indices.TryGetValue(name, out i) ? fields[i] : "";
                if (value.Length == 0 && fallback != null) value = Get(fallback);
                return value;
            }

            string Check(string value, string name, int width, bool optional = false)
            {
                if (value.Length > width || (!optional && value.Length == 0)) throw Error(5, line, name);
                foreach (char c in value) if (c < '!' || c > '~') throw Error(5, line, name);
                return value;
            }

            string Chain(string id)
            {
                Check(id, "asym_id", 80, true);
                if (id == "") return " ";
                string mapped;
                if (info.chain_map.TryGetValue(id, out mapped)) return mapped;
                if (id.Length == 1 && assigned.Add(id)) mapped = id;
                else
                {
                    foreach (char c in Chains)
                        if (assigned.Add(c.ToString())) { mapped = c.ToString(); break; }
                    if (mapped == null) throw Error(7, line);
                }
                info.chain_map.Add(id, mapped);
                return mapped;
            }

            string Coordinate(string name)
            {
                decimal value;
                if (!Decimal.TryParse(Get(name), NumberStyles.Float, Invariant, out value) ||
                    value < -1000 || value >= 10000) throw Error(6, line, name);
                decimal rounded = Decimal.Round(value, 3, MidpointRounding.AwayFromZero);
                string text = rounded.ToString("0.000", Invariant);
                if (text.Length > 8) throw Error(6, line, name);
                if (rounded != value)
                {
                    info.rounded_coordinates++;
                    info.max_rounding_angstrom = Math.Max(info.max_rounding_angstrom, Math.Abs(value - rounded));
                }
                return text.PadLeft(8);
            }

            string Auxiliary(string name)
            {
                // Occupancy and B factor are not read by HOLE. Leave unrepresentable
                // fields empty instead of letting them spill into the next column.
                string text = Get(name);
                if (text.Length == 0) return "      ";
                decimal value;
                if (Decimal.TryParse(text, NumberStyles.Float, Invariant, out value))
                {
                    string result = value.ToString("0.00", Invariant);
                    if (result.Length <= 6) return result.PadLeft(6);
                }
                info.omitted_aux_fields++;
                return "      ";
            }

            string Serial()
            {
                if (info.atoms <= 99999) return info.atoms.ToString(Invariant).PadLeft(5);
                // The HOLE reader skips columns 7–11. Hybrid-36 keeps these
                // serials unique for coordinate sets larger than 99,999 atoms.
                info.hybrid36_serials = true;
                int n = info.atoms - 100000 + 10 * 36 * 36 * 36 * 36;
                var buffer = new char[5];
                for (int i = 4; i >= 0; i--) { buffer[i] = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"[n % 36]; n /= 36; }
                return new string(buffer);
            }

            public void Write(string[] values, int row)
            {
                line = row;
                fields = values;
                token.ThrowIfCancellationRequested();
                if (++info.atoms > 1000000) throw Error(9, row);
                string model = Check(Get("pdbx_PDB_model_num"), "pdbx_PDB_model_num", 20, true);
                if (info.model == null) info.model = model;
                if (info.model != model) throw Error(1, row);

                string group = Get("group_PDB").ToUpperInvariant();
                if (group == "" && !indices.ContainsKey("group_PDB")) group = "ATOM";
                if (group != "ATOM" && group != "HETATM") throw Error(5, row, "group_PDB");
                if (group == "HETATM") info.hetero_atoms++;

                string atom = Check(Get("auth_atom_id","label_atom_id"), "atom_id", 4);
                string residue = Check(Get("auth_comp_id","label_comp_id"), "comp_id", 3);
                string chain = Chain(Get("auth_asym_id","label_asym_id"));
                string alt = Check(Get("label_alt_id","auth_alt_id"), "label_alt_id", 1, true);
                string insertion = Check(Get("pdbx_PDB_ins_code"), "pdbx_PDB_ins_code", 1, true);
                string element = Check(Get("type_symbol"), "type_symbol", 2, true).ToUpperInvariant();
                string sequence = Get("auth_seq_id","label_seq_id");
                int number;
                if (!Int32.TryParse(sequence, NumberStyles.AllowLeadingSign, Invariant, out number) ||
                    number < -999 || number > 9999) throw Error(5, row, "seq_id");

                // tsatr.f uses column 13 as HTEST and columns 14–17 as ATBRK.
                // PDB places one-letter elements in column 14, including CA in amino acids.
                if (atom.Length < 4 && element.Length < 2 && !Char.IsDigit(atom[0])) atom = " " + atom;
                file.WriteLine(group.PadRight(6) + Serial() + " " + atom.PadRight(4) + alt.PadRight(1) +
                    residue.PadLeft(3) + " " + chain + number.ToString(Invariant).PadLeft(4) + insertion.PadRight(1) +
                    "   " + Coordinate("Cartn_x") + Coordinate("Cartn_y") + Coordinate("Cartn_z") +
                    Auxiliary("occupancy") + Auxiliary("B_iso_or_equiv") + "          " + element.PadLeft(2) + "  ");
            }
        }
    }
}
