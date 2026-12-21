"""Assemble a new local ZIP from named inputs only. Never replace a prior package."""
import hashlib
import json
import os
from pathlib import Path
import re
import sys
import zipfile

VERSION = Path(__file__).resolve().parent
ROOT = VERSION.parent
WORK = ROOT / "build/v051"
APP = WORK / "app"
DOC = VERSION / "packaging"
DEPS = ROOT / "v03/vendor"
NAME = "PoreLink-0.5.1-x64"


def digest(b):
    return hashlib.sha256(b).hexdigest()


def read(p):
    return json.loads(p.read_bytes())


def require(ok, why):
    if not ok:
        raise ValueError(why)


def assemble():
    files = {}

    def add(key, source):
        require(key not in files, key)
        files[key] = source.read_bytes()

    run = read(WORK / "engine.json")["run"]
    require(re.fullmatch(r"engine-[a-z0-9_]{8}", run), "engine run")
    rebuild = WORK / run
    proof = read(rebuild / "rebuild.json")
    require(proof["release_match"] and proof["changed_objects"] == ["vertim.o"] and len(proof["members"]) == 51 and
            proof["members"] == (VERSION / "members.txt").read_text().split(), "Wrong relink set")
    for f in ("PoreLink.exe", "engine/hole.exe", "rad/simple.rad", "examples/1grm_single.pdb",
              "WebView2Loader.dll", "Microsoft.Web.WebView2.WinForms.dll", "Microsoft.Web.WebView2.Core.dll"):
        add(f, APP / f)
    require(proof["engine_sha256"] == digest(files["engine/hole.exe"]) ==
            "2c0340bf3ee35f1904b3c3245807e0b24936cc3642cbe2ab9c126b82b3c842cc", "Changed engine")
    require(digest(files["rad/simple.rad"]) ==
            "d09b6e01434d7f76bed6dfe61e51a936c6820030bcaf52a86fd13a39d5207a73", "Changed radii")
    for f in ("使用说明.txt", "README-English.txt", "CITATION.cff", "NOTICE.txt", "LICENSE"):
        add(f, DOC / f)
    add("examples/1grm_single.cif", ROOT / "packaging/examples/1grm_single.cif")
    add("licenses/HOLE-origin.txt", ROOT / "packaging/licenses/HOLE-origin.txt")
    add("licenses/HOLE-Apache-2.0.txt", ROOT / "vendor/2.2.005/linux/LICENSE")
    for f in ("sources.json", "3dmol/3Dmol-min.js.LICENSE.txt", "3dmol/LICENSE",
              "webview2/LICENSE.txt", "webview2/NOTICE.txt"):
        add("licenses/viewer/" + f, DEPS / f)
    runtime = ROOT / "engine/licenses"
    for f in ("COPYING.MinGW-w64-runtime.txt", "COPYING.MinGW-w64.txt", "GCC-3.txt",
              "GCC-Runtime-Exception.txt", "MinGW-w64-DISCLAIMER.PD.txt", "MinGW-w64-DISCLAIMER.txt",
              "MinGW-w64-authors.txt", "MinGW-w64.txt", "Winpthreads.txt",
              "libquadmath-LGPL-2.1.txt", "sources.json"):
        add("licenses/runtime/" + f, runtime / f)
    add("licenses/runtime/runtime-notices.txt", DOC / "runtime-notices.txt")
    for f in ("libquadmath-16.2.0-source.tar.xz", "libquadmath-credits.txt", "runtime-lock.json",
              "config.h", "rebuild_runtime.py", "RELINK.md"):
        add("licenses/runtime/" + f, VERSION / "runtime" / f)
    for f in ("HOLE-file-notices.txt", "HOLE-inputs.tsv"):
        add("licenses/" + f, DOC / f)
    libspec = read(VERSION / "runtime/runtime-lock.json")
    for name, key in [("libquadmath-16.2.0-source.tar.xz", "source_sha256"), ("config.h", "config_sha256")]:
        require(digest(files["licenses/runtime/" + name]) == libspec[key], "Wrong " + name)
    archive = "licenses/runtime/hole-relink.zip"
    add(archive, rebuild / "hole-relink.zip")
    require(digest(files[archive]) == proof["zip_sha256"], "Wrong archive")
    for k, ref in read(runtime / "sources.json").items():
        require(digest(files["licenses/runtime/" + k]) == ref["sha256"], "Wrong licence " + k)
    lock = read(VERSION / "engine-lock.json")
    man = lock["upstream"]
    compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    cc = digest(compiler.read_bytes())
    require(cc == "eca02e6b15cde93009a59a3d129d5a77fb5008f2e1cf62cf573b6737c747ecc3", "Check C# version")
    tool = lock["toolchain"]
    embedded = [DEPS / "3dmol/3Dmol-min.js"] + [VERSION / "viewer" / x for x in
                ("index.html", "mesh.js", "viewer.css", "viewer.js")]
    meta = dict(schema_version="1.0", application="PoreLink", application_version="0.5.1",
          platform="Windows x64", hole_version="2.2.005", source_commit=man["commit"],
          official={k:{t:man[k][t] for t in ("url","sha256")} for k in ("source","linux")},
          engine=dict(sha256=proof["engine_sha256"], compiler="WinLibs GCC 16.2.0 x64 UCRT POSIX SEH r3",
                      toolchain_url=tool["archive"], toolchain_sha256=tool["sha256"],
                      relink_sha256=proof["zip_sha256"], archive_members=proof["members"]),
          app=dict(sha256=digest(files["PoreLink.exe"]), compiler="Microsoft C# 14.8.10001.0",
                   compiler_sha256=cc), standard_version="1.4", result_schema="1.1",
          viewer={"3Dmol.js":"2.5.5", "webview2_sdk":"1.0.4402.50", "runtime":"System WebView2 and WebGL",
                  "sources":"licenses/viewer/sources.json", "embedded":{p.name:digest(p.read_bytes()) for p in embedded}})
    meta["engine"].update(reference=proof["reference_engine"], display_change=proof["changed_objects"],
            unchanged_objects=proof["unchanged_objects"], libquadmath_source=libspec["source_sha256"],
            notices="licenses/HOLE-file-notices.txt", runtime="licenses/runtime/RELINK.md")
    files["build-info.json"] = (json.dumps(meta, indent=2) + "\n").encode()
    files["SHA256SUMS.txt"] = "".join(f"{digest(files[k])}  {k}\n" for k in sorted(files)).encode()
    return files


if __name__ == "__main__":
    label = sys.argv[1]
    require(re.fullmatch("candidate-[0-9]+", label), "Use a fresh candidate number")
    output = WORK / (label + ".zip")
    members = assemble()
    with zipfile.ZipFile(output, "x") as z:
        for name, data in sorted(members.items()):
            z.writestr(NAME + "/" + name, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    print(output, len(members), digest(output.read_bytes()))
