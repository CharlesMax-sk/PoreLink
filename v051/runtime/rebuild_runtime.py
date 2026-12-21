"""Build the supplied libquadmath and relink the independent HOLE executable. Python 3.12+."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import zipfile

HERE = Path(__file__).resolve().parent
SPEC = json.loads((HERE / "runtime-lock.json").read_bytes())
GCC = "gcc-16.2.0"
FLAGS = ["-fd-lines-as-comments", "-fbackslash", "-std=legacy", "-static"]


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def require(ok, message):
    if not ok:
        raise ValueError(message)


def save(path, obj):
    path.write_text(json.dumps(obj, indent=2) + "\n", encoding="utf-8", newline="\n")


def unpack(dest):
    src = HERE / "libquadmath-16.2.0-source.tar.xz"
    require(digest(src) == SPEC["source_sha256"], "Unexpected source archive")
    require(digest(HERE / "config.h") == SPEC["config_sha256"], "Unexpected reference config")
    dest.mkdir(parents=True, exist_ok=False)
    with tarfile.open(src, "r:xz") as arc:
        entries = arc.getmembers()
        require(len(entries) == SPEC["source_count"] and all(e.isfile() and
                e.name.startswith(GCC + "/") for e in entries), "Invalid file inventory")
        arc.extractall(dest, filter="data")
    shutil.copyfile(HERE / "config.h", dest / "config.h")


def runner(tools, cwd):
    windows = Path(os.environ["SystemRoot"])
    env = dict(SystemRoot=str(windows), WINDIR=str(windows), TMP=str(cwd), TEMP=str(cwd), LANG="C",
               PATH=os.pathsep.join(map(str, [tools, windows / "System32", windows])))

    def run(cmd, *args):
        argv = [str(tools / (cmd + ".exe")), *map(str, args)]
        task = subprocess.run(argv, env=env, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                              stdin=subprocess.DEVNULL, timeout=240)
        with (cwd / "commands.log").open("ab") as fh:
            fh.write((subprocess.list2cmdline(argv) + "\n").encode() + task.stdout)
        task.check_returncode()
        return task.stdout.decode(errors="replace")
    return run


def build(dest, tools, custom):
    # Only the unmodified reference build checks the vendor hashes. Local edits are supported.
    if not custom:
        for name, expected in SPEC["toolchain"]["files"].items():
            require(digest(tools.parent / name) == expected, "Different compiler input " + name)
    work = dest / "objects"
    work.mkdir(exist_ok=False)
    source = dest / GCC / "libquadmath"
    shutil.copyfile(dest / "config.h", work / "config.h")
    run = runner(tools, work)
    require(run("gcc", "-dumpmachine").strip() == SPEC["target"], "Wrong platform")
    paths = [x["source"] for x in SPEC["objects"]]
    names = [x["object"] for x in SPEC["objects"]]
    require(len(names) == len(set(names)) == 114, "Object list")
    # Short relative names also work in a fresh source extraction under a long Windows path.
    relative = Path("..") / GCC / "libquadmath"
    flags = ["-DHAVE_CONFIG_H", "-I.", "-I" + str(relative), "-I" + str(relative.parent / "include"),
             "-march=nocona", "-msahf", "-mtune=generic", "-O2", "-c"]
    for start in range(0, len(paths), 15):
        run("gcc", *flags, *[relative / f for f in paths[start:start+15]])
    run("strip", "--strip-debug", *names)
    changed = [o["object"] for o in SPEC["objects"] if digest(work / o["object"]) != o["sha256"]]
    require(custom or not changed, "Unexpected reference object changes " + str(changed))
    run("ar", "rcsD", "libquadmath.a", *names)
    require(run("ar", "t", "libquadmath.a").split() == names, "Wrong archive order")
    library = digest(work / "libquadmath.a")
    require(custom or library == SPEC["rebuilt_archive"], "Archive differs")
    save(work / "build.json", dict(custom=custom, library=library, changed=changed,
         compiler=digest(tools / "gcc.exe"), config=digest(work / "config.h"),
         objects={f:digest(work / f) for f in names},
         sources={f:digest(source / f) for f in paths}))
    print("Built", len(names), "objects. Differences from reference:", changed, library)


def link(dest, tools, archive, replacement):
    work = dest / "linked"
    work.mkdir(exist_ok=False)
    with zipfile.ZipFile(archive) as z:
        require(sorted(z.namelist()) == ["hole.a", "hole.o", "win_system.o"], "Unexpected relink archive")
        for name in z.namelist():
            (work / name).write_bytes(z.read(name))
    lib = work / "libquadmath.a"
    shutil.copyfile(replacement, lib)
    run = runner(tools, work)
    run("gfortran", *FLAGS, "-L.", "hole.o", "hole.a", "win_system.o",
        "-Wl,--wrap=system,--no-insert-timestamp,-Map,hole.map", "-o", "hole.exe")
    data = (work / "hole.map").read_text(errors="replace").replace("\\", "/")
    paths = set(re.findall(r"(?m)^(\S*libquadmath\.a)\(", data))
    require(paths and all(Path(p).name == "libquadmath.a" and (work / p).resolve() == lib
                          for p in paths), "Linker did not use the requested library: " + str(paths))
    used = sorted(set(re.findall(r"libquadmath\.a\(([^)]+)\)", data)))
    save(work / "link.json", dict(relink=digest(archive), replacement=digest(lib),
        engine=digest(work / "hole.exe"), objects=used, paths=sorted(paths)))
    print("Relinked", work / "hole.exe", digest(work / "hole.exe"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("step", choices=["extract", "build", "link"])
    parser.add_argument("work", type=Path, help="Use a fresh working directory outside the application")
    parser.add_argument("--custom", action="store_true", help="Build edited library sources")
    parser.add_argument("--archive", type=Path, default=HERE / "hole-relink.zip")
    parser.add_argument("--library", type=Path, help="A compatible static replacement library")
    parser.add_argument("--mingw", type=Path, default=os.getenv("PORELINK_MINGW64"))
    opt = parser.parse_args()
    dest = opt.work.resolve()
    if opt.step == "extract":
        unpack(dest)
        return
    require(opt.mingw is not None, "Set PORELINK_MINGW64 or supply --mingw")
    tools = opt.mingw.resolve() / "bin"
    if opt.step == "build":
        build(dest, tools, opt.custom)
    else:
        dest.mkdir(exist_ok=True, parents=True)
        lib = opt.library or dest / "objects/libquadmath.a"
        link(dest, tools, opt.archive, lib)


if __name__ == "__main__":
    main()
