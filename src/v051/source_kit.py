"""Prepare the independent local review tree without old release archives or private test runs."""
from pathlib import Path
import json
import hashlib
import re
import sys
import zipfile

V = Path(__file__).resolve().parent
ROOT = V.parent
NAME = "PoreLink-0.5.1-source-local"
WORK = ROOT / "build/v051"


def items():
    lock = json.loads((V / "engine-lock.json").read_bytes())
    inventory = {}
    def put(name, source=None):
        if name in inventory or name.startswith("/") or ".." in Path(name).parts:
            raise ValueError(name)
        inventory[name] = (ROOT / (source or name)).read_bytes()

    for row in lock["inputs"]:
        name = "vendor/2.2.005/source/" + row["official"] if "official" in row else row["added"]
        put(name)
        if hashlib.sha256(inventory[name]).hexdigest() != row["sha256"]:
            raise ValueError("Unexpected source " + name)
    if len(inventory) != 57:
        raise ValueError("Expect 55 original files and two C adapters")
    for f in ("LICENSE", "rad/simple.rad", "examples/01_gramicidin_1grm/1grm_single.pdb",
              "examples/03_maltoporin_1af6/03_1af6.pdb", "doc/hole_test/hole_out.txt"):
        put("vendor/2.2.005/linux/" + f)
    put("vendor/2.2.005/source/LICENSE")
    put("packaging/licenses/HOLE-origin.txt")
    put("packaging/examples/1grm_single.cif")
    for name in ("LICENSE", "CITATION.cff", "NOTICE.txt"):
        put(name, "v051/packaging/" + name)
    put("README.md","v051/BUILD.md")
    for f in ("app.manifest", "sources.ps1","build.ps1","test.ps1","tests/WorkerChecks.cs"):
        put("v051/app/" + f)
    for f in ("BatchExport","Cif","Engine","Jobs","Lang","MainWindow","OpenViewer","Citation","Plot",
              "ProfileReader","Program","SceneReader","Ui","Contracts","ViewerWindow"):
        put("v051/app/" + f + ".cs")
    for f in ("engine-lock.json","notice.py","relink.py","members.txt","package.py","BUILD.md","source_kit.py",
              "viewer/mesh.js","viewer/index.html","viewer/viewer.css","viewer/viewer.js"):
        put("v051/" + f)
    for f in ("README-English.txt","使用说明.txt","runtime-notices.txt","LICENSE","CITATION.cff","NOTICE.txt"):
        put("v051/packaging/" + f)
    put("v051/tests/replace_library.py")
    for f in ("GuiCheck.cs","Bilingual.cs","Linkage.cs","Fallback.cs","check.ps1","fallback.ps1"):
        put("v051/tests/gui/"+f)
    for f in ("sources.json","3dmol/3Dmol-min.js","3dmol/3Dmol-min.js.LICENSE.txt","3dmol/LICENSE",
              "webview2/Microsoft.Web.WebView2.Core.dll","webview2/Microsoft.Web.WebView2.WinForms.dll",
              "webview2/WebView2Loader.dll","webview2/LICENSE.txt","webview2/NOTICE.txt"):
        put("v03/vendor/" + f)
    for f in ("COPYING.MinGW-w64-runtime.txt", "COPYING.MinGW-w64.txt", "GCC-3.txt",
              "GCC-Runtime-Exception.txt", "MinGW-w64-DISCLAIMER.PD.txt", "MinGW-w64-DISCLAIMER.txt",
              "MinGW-w64-authors.txt", "MinGW-w64.txt", "Winpthreads.txt",
              "libquadmath-LGPL-2.1.txt", "sources.json"):
        put("engine/licenses/" + f)
    for f in ("libquadmath-16.2.0-source.tar.xz", "libquadmath-credits.txt", "runtime-lock.json",
              "config.h", "rebuild_runtime.py", "RELINK.md"):
        put("v051/runtime/" + f)
    for f in ("HOLE-file-notices.txt", "HOLE-inputs.tsv"):
        put("v051/packaging/" + f)
    inventory["SHA256SUMS.txt"] = "".join(hashlib.sha256(inventory[k]).hexdigest() + "  " + k + "\n"
                                             for k in sorted(inventory)).encode()
    return inventory


if __name__ == "__main__":
    label = sys.argv[1]
    if not re.fullmatch("source-[0-9]+", label):
        raise ValueError("Use a fresh source number")
    WORK.mkdir(exist_ok=True, parents=True)
    files = items()
    dest = WORK / (label + ".zip")
    with zipfile.ZipFile(dest, "x") as z:
        for k in sorted(files):
            z.writestr(zipfile.ZipInfo(NAME + "/" + k, (1980,1,1,0,0,0)), files[k],
                       compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    print(dest, len(files), hashlib.sha256(dest.read_bytes()).hexdigest())
