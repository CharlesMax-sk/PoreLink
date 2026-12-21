"""Rebuild only the HOLE objects actually used by PoreLink. No upstream file is edited."""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import zipfile
from notice import instrument

VERSION = Path(__file__).resolve().parent
ROOT = VERSION.parent
WORK = ROOT / "build/v051"
VENDOR = ROOT / "vendor/2.2.005"
TOOLS = Path(os.environ.get("PORELINK_MINGW64", ROOT / "build/engine/mingw64")).resolve() / "bin"
FLAGS = ["-fd-lines-as-comments", "-fbackslash", "-std=legacy", "-static"]


def check(ok, label):
    if not ok:
        raise ValueError(label)


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf8", newline="\n")


def clean_env(cwd):
    windows = Path(os.environ["SystemRoot"])
    return dict(SystemRoot=str(windows), WINDIR=str(windows), TMP=str(cwd), TEMP=str(cwd),
                LANG="C", PATH=os.pathsep.join(map(str, [TOOLS, windows / "System32", windows])))


def main():
    WORK.mkdir(exist_ok=True, parents=True)
    audit = json.loads((VERSION / "engine-lock.json").read_bytes())
    expected = "27d59d9c01abf2ab32362bdee7e700783c3a8af9e1e718aea05ea3b2ce497a33"
    check(audit["hole_exe_sha256"] == expected, "Unknown reference")
    for path, fingerprint in audit["toolchain"]["files"].items():
        check(sha(TOOLS.parent / path) == fingerprint, "Compiler dependency mismatch " + path)
    members = (VERSION / "members.txt").read_text().split()
    check(len(members) == 51 and set(members) == set(audit["linked_from_hole_a"])
          and not {"qhsp.o", "qhps.o", "hole.o"}.intersection(members), "Wrong object selection")
    obj = ["hole.o"] + [o for o in members if o != "vertim.o"]
    sources = [o[:-2] + ".f" for o in obj]
    needed = set(sources + ["source.apache", "makver.f", "VTCONTROLINC", "FREDAINC",
                           "makver_system.c", "win_system.c"])
    out = Path(tempfile.mkdtemp(dir=WORK, prefix="engine-"))
    print(out, flush=True)
    stage = out / "compile"
    stage.mkdir()
    inputs = {}
    for item in audit["inputs"]:
        name = item["staged"]
        if name in needed:
            src = (VENDOR / "source" / item["official"] if "official" in item else ROOT / item["added"])
            check(sha(src) == item["sha256"], "Unexpected input " + name)
            shutil.copyfile(src, stage / name)
            inputs[src.relative_to(ROOT).as_posix()] = item["sha256"]
    check(len(inputs) == len(needed) == 57, "Incomplete inputs")

    def run(command, *args, cwd=stage, extra=None):
        exe = (cwd if command == "makver" else TOOLS) / (command + ".exe")
        proc = subprocess.run([exe, *args], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                              stderr=subprocess.STDOUT, timeout=180, cwd=cwd,
                              env=clean_env(cwd) | (extra or {}))
        with (out / "commands.log").open("ab") as log:
            log.write(("> " + " ".join([command, *args]) + "\n").encode() + proc.stdout)
        if proc.returncode:
            raise RuntimeError(proc.stdout.decode(errors="replace")[-1500:])
        return proc.stdout.decode(errors="replace")

    run("gcc", "-Wall", "-Wextra", "-Werror", "-c", "makver_system.c", "win_system.c")
    run("gfortran", "makver.f", "makver_system.o", "-static", "-Wl,--wrap=system", "-o", "makver.exe")
    fields = dict(re.findall(r'^export (Hole\w+)="([^"]+)"', (stage / "source.apache").read_text(), re.M))
    check(fields == audit["release"], "Version metadata mismatch")
    run("makver", extra=fields)
    check(sha(stage / "vertim.f") == audit["generated_vertim_f_sha256"], "Version generator changed")
    run("gfortran", *FLAGS, "-c", *sources)
    run("gfortran", "-c", "-O", "vertim.f")
    checks = {o:sha(stage / o) for o in [*members, "hole.o", "win_system.o"]}
    for o, digest in checks.items():
        check(digest == audit["objects"][o], "Changed object " + o)
    run("ar", "rcsD", "hole.a", *members)
    # Verify the historical target first, then rebuild only the generated display.
    run("gfortran", *FLAGS, "hole.o", "hole.a", "win_system.o",
        "-Wl,--wrap=system,--no-insert-timestamp,-Map,reference.map", "-o", "reference.exe")
    check(sha(stage / "reference.exe") == expected, "Historical reproduction failed")
    release = audit["notice_release"]
    display = out / "display"
    display.mkdir()
    for item in ("hole.o", "hole.a", "win_system.o"):
        shutil.copyfile(stage / item, display / item)
    (display / "vertim.f").write_bytes(instrument((stage / "vertim.f").read_bytes()))
    run("gfortran", "-c", "-O", "vertim.f", cwd=display)
    run("ar", "rcsD", "hole.a", "vertim.o", cwd=display)
    for name in ["vertim.f", "vertim.o", "hole.a"]:
        check(sha(display / name) == release[name], "Display build changed " + name)
    checks["vertim.o"] = sha(display / "vertim.o")
    archive = out / "hole-relink.zip"
    with zipfile.ZipFile(archive, "x") as z:
        for name in ["hole.o", "hole.a", "win_system.o"]:
            z.writestr(zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0)), (display / name).read_bytes(),
                       compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
    # Relink from the exact distributable in an otherwise empty directory.
    clean = out / "verify"
    clean.mkdir()
    with zipfile.ZipFile(archive) as z:
        z.extractall(clean)
    check(run("ar", "t", "hole.a", cwd=clean).splitlines() == members, "Archive order")
    run("gfortran", *FLAGS, "hole.o", "hole.a", "win_system.o",
        "-Wl,--wrap=system,--no-insert-timestamp,-Map,hole.map", "-o", "hole.exe", cwd=clean)
    link_map = (clean / "hole.map").read_text(errors="replace")
    linked = set(re.findall(r"hole\.a\((\w+\.o)\)", link_map))
    check(linked == set(members), "Unexpected link map")
    check(sha(clean / "hole.exe") == release["hole.exe"], "Engine mismatch")
    changed = [k for k,digest in checks.items() if audit["objects"][k] != digest]
    check(changed == ["vertim.o"], "Non-display object changed")
    write_json(out / "rebuild.json", dict(inputs=inputs, objects=checks, members=members,
               linked=sorted(linked), zip_sha256=sha(archive), hole_a_sha256=sha(clean / "hole.a"),
               engine_sha256=sha(clean / "hole.exe"), reference_engine=expected,
               changed_objects=changed, reference_rebuilt=True, unchanged_objects=52,
               release_match=True))
    write_json(WORK / "engine.json", {"run":out.name})
    print("Historical engine reproduced. 52 objects identical. Only VERTIM changed.", release["hole.exe"])


if __name__ == "__main__":
    main()
