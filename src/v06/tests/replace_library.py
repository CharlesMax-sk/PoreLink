"""Build both libraries from a fresh portable ZIP. All edits stay in a dedicated QA tree."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "build/v06"


def sha(f):
    return hashlib.sha256(f.read_bytes()).hexdigest()


def read(f):
    return json.loads(f.read_bytes())


def main():
    package = Path(sys.argv[1]).resolve(strict=True)
    OUT.mkdir(parents=True, exist_ok=True)
    qa = Path(tempfile.mkdtemp(prefix="runtime-qa-", dir=OUT))
    print(qa, flush=True)
    with zipfile.ZipFile(package) as z:
        assert all(p.startswith("PoreLink-0.6.0-x64/") and ".." not in Path(p).parts for p in z.namelist())
        z.extractall(qa)
    app = qa / "PoreLink-0.6.0-x64"
    script = app / "licenses/runtime/rebuild_runtime.py"
    record = {"package": sha(package), "script": sha(script)}
    for mode in ("reference", "custom"):
        dest = qa / mode

        def step(cmd, *options):
            subprocess.run([sys.executable, "-B", script, cmd, dest, *options], cwd=qa, check=True, timeout=360)

        step("extract")
        path = dest / "gcc-16.2.0/libquadmath/printf/quadmath-printf.c"
        orig = sha(path)
        if mode == "custom":
            with path.open("ab") as fh:
                fh.write(b'\n/* 2026-12-21 PoreLink local test only. LGPL terms retained. */\n'
                         b'__attribute__((constructor)) static void porelink_test(void) {\n'
                         b'  fputs("PORELINK_LOCAL_RUNTIME_TEST\\n", stderr);\n}\n')
        step("build", *(["--custom"] if mode == "custom" else []))
        step("link")
        build = read(dest / "objects/build.json")
        link = read(dest / "linked/link.json")
        assert len(build["objects"]) == 114 and build["library"] == link["replacement"]
        assert build["changed"] == (["quadmath-printf.o"] if mode == "custom" else [])
        assert "quadmath-printf.o" in link["objects"] and len(link["objects"]) == 19
        assert (sha(app / "engine/hole.exe") == link["engine"]) == (mode == "reference")
        record[mode] = dict(original_source=orig, actual_source=sha(path), count=len(build["objects"]),
                            changed=build["changed"], link=link)
        (qa / "runtime-check.json").write_text(json.dumps(record, indent=2), encoding="utf8")
    assert record["custom"]["link"]["objects"] == record["reference"]["link"]["objects"]
    print("PASS reference, modified source, local library selection and 19-object link set.")


if __name__ == "__main__":
    main()
