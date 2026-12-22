"""Assemble PoreLink from the verified source build or the public 0.5.1 engine kit."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parent
WORK = ROOT / 'build/v06'
APP = WORK / 'app'
VERSION = '0.6.0'
PARENT = 'df6e8fcd2b3b9c2ab65574562b2212d43e5fb00c'
PARENT_SHA = '639bbfdeaa2de6d585fd8f2a94098b309dc286bd3346bb2adc89a4c711ec37df'
ASSETS = ['index.html', 'viewer.js', 'viewer.css', 'mesh.js', 'overlay.html', 'overlay.js', 'overlay.css']


def digest(data):
    return hashlib.sha256(data).hexdigest()


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def base():
    from io import BytesIO
    blob = Path(os.environ['PORELINK_051']).read_bytes()
    check(digest(blob) == PARENT_SHA, 'Expected the released 0.5.1 portable archive')
    with ZipFile(BytesIO(blob)) as z:
        files = {p.split('/', 1)[1]: z.read(p) for p in z.namelist()}
    for line in files['SHA256SUMS.txt'].decode().splitlines():
        value, key = line.split('  ', 1)
        check(digest(files[key]) == value, key)
    meta = json.loads(files['build-info.json'])
    library = ROOT / 'v03/vendor/3dmol/3Dmol-min.js'
    check(digest(library.read_bytes()) == meta['viewer']['embedded'][library.name], library)
    for name in files:
        if name.endswith('.dll'):
            check((ROOT/'v03/vendor/webview2'/name).read_bytes() == files[name], name)
    check((ROOT/'vendor/2.2.005/linux/rad/simple.rad').read_bytes() == files['rad/simple.rad'], 'radii')
    return files, meta


def package(target):
    use_parent = bool(os.environ.get('PORELINK_051'))
    if use_parent:
        files, meta = base()
    else:
        folder = ROOT/'build/v051'
        run = json.loads((folder/'engine.json').read_bytes())['run']
        check(re.fullmatch(r'engine-[a-z0-9_]{8}', run), 'engine run')
        engine = (folder/run/'verify/hole.exe').read_bytes()
        check(digest(engine) == '2c0340bf3ee35f1904b3c3245807e0b24936cc3642cbe2ab9c126b82b3c842cc', 'engine')
        if target == 'prepare':
            files = {'engine/hole.exe': engine}
        else:
            from source_inputs import assemble
            files = assemble()
            meta = json.loads(files['build-info.json'])
    if target == 'prepare':
        path = WORK/'parent/hole.exe'
        path.parent.mkdir(parents=True, exist_ok=True)
        if not path.exists():
            with path.open('xb') as f:
                f.write(files['engine/hole.exe'])
        check(path.read_bytes() == files['engine/hole.exe'], path)
        print('Verified HOLE engine', digest(path.read_bytes()))
        return
    check(re.fullmatch('candidate-[0-9]+', target), 'Choose a fresh candidate-N number')
    for key in files:
        if key.endswith('.dll') or key in ('engine/hole.exe', 'rad/simple.rad', 'examples/1grm_single.pdb'):
            check((APP/key).read_bytes() == files[key], key)
    csc = Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    check(digest(csc.read_bytes()) == meta['app']['compiler_sha256'], 'Compiler version changed')
    files['PoreLink.exe'] = (APP/'PoreLink.exe').read_bytes()
    for name in ['使用说明.txt', 'README-English.txt', 'CITATION.cff', 'NOTICE.txt']:
        files[name] = (SOURCE/'packaging'/name).read_bytes()
    files['licenses/runtime/RELINK.md'] = (ROOT/'v051/runtime/RELINK.md').read_bytes()
    files['licenses/runtime/runtime-notices.txt'] = (SOURCE/'packaging/runtime-notices.txt').read_bytes()
    meta.update(application_version=VERSION, standard_version='1.5', distribution='portable',
                engine_input='v0.5.1' if use_parent else 'source',
                parent_release=dict(version='0.5.1', commit=PARENT, archive_sha256=PARENT_SHA))
    meta['app']['sha256'] = digest(files['PoreLink.exe'])
    meta['viewer']['embedded'].update({asset:digest((SOURCE/'viewer'/asset).read_bytes()) for asset in ASSETS})
    meta['app']['sources'] = {p.name:digest(p.read_bytes()) for p in sorted((SOURCE/'app').iterdir())
                              if p.suffix in ('.cs', '.manifest', '.ps1') and p.name != 'test.ps1'}
    for asset in ASSETS:
        check((SOURCE/'viewer'/asset).read_bytes() in files['PoreLink.exe'], asset)
    check(len(files) == 43, 'Unexpected inventory')
    files['build-info.json'] = (json.dumps(meta, indent=2)+'\n').encode()
    del files['SHA256SUMS.txt']
    files['SHA256SUMS.txt'] = ''.join(f'{digest(v)}  {p}\n' for p,v in sorted(files.items())).encode()
    out = WORK/(target+'.zip')
    with ZipFile(out, 'x', ZIP_DEFLATED, compresslevel=9) as z:
        for key, value in sorted(files.items()):
            z.writestr(f'PoreLink-{VERSION}-x64/{key}', value)
    print(out, len(files), digest(out.read_bytes()))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('target', help='prepare or a fresh candidate-N label')
    package(parser.parse_args().target)
