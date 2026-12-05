"""Inventory the supplied Grafix packages without installing or launching them."""

import argparse
import configparser
from collections import Counter
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import shutil
import struct
import subprocess
import tempfile
import zipfile


APPS = ('Contix', 'Gestix', 'Imobix', 'Salix')
CORE_FILES = {
    f'{app}{tail}'.lower()
    for app in APPS for tail in ('10.mde', 'BE.mdb', 'Istoric.txt', '.chm', '.lnk')
} | {
    *(f'update_{app}.mde'.lower() for app in APPS),
    'upd_salix10.mde', 'upd_salix10.mdb', 'update_contix2015.mde', 'utils.mde',
    'oauth2-anaf.exe', 'dukintegrator.jar', 'download.jar', 'dukintegrator.bat',
    '7za.exe', 'unins000.exe', 'system.mdw', 'd112validator.jar', 'd112pdf.jar',
    'd394validator.jar', 'd394pdf.jar', 'installopfv2022.exe',
}
JARS = (
    'DUKIntegrator.jar', 'dist/DUKIntegrator.jar', 'Download.jar',
    'D112Validator.jar', 'D112Pdf.jar', 'D394Validator.jar', 'D394Pdf.jar',
)


def digest(stream):
    return hashlib.file_digest(stream, 'sha256').hexdigest()


def identity(path, root):
    with path.open('rb') as stream:
        return {'path': path.relative_to(root).as_posix(), 'bytes': path.stat().st_size,
                'sha256': digest(stream)}


def member_identity(archive, info, include_sha256):
    result = {'path': info.filename, 'bytes': info.file_size,
              'packedBytes': info.compress_size, 'crc32': f'{info.CRC:08x}'}
    if include_sha256:
        with archive.open(info) as stream:
            result['sha256'] = digest(stream)
    return result


def read_zip(archive, archive_name, depth=0):
    members = [info for info in archive.infolist() if not info.is_dir()]
    result = {
        'files': len(members),
        'expandedBytes': sum(info.file_size for info in members),
        'extensions': dict(sorted(Counter(
            PurePosixPath(info.filename).suffix.lower() or '(none)' for info in members
        ).items())),
    }
    path_parts = [PurePosixPath(info.filename).parts for info in members]
    if len(members) > 100:
        result['topLevelFolders'] = dict(sorted(Counter(
            parts[1] for parts in path_parts if len(parts) >= 3
        ).items()))
        selected = [info for info, parts in zip(members, path_parts)
                    if len(parts) == 2 and parts[-1].lower() in CORE_FILES]
        result['selection'] = 'Core program files in the top-level Grafix folder'
    else:
        selected = [info for info in members
                    if PurePosixPath(info.filename).suffix.lower() not in ('.pdf', '.xml')]
        result['selection'] = 'Package members excluding PDF and XML payloads'

    can_hash = depth != 0 or len(members) <= 100 or archive_name.startswith('Grafix-')
    result['members'] = [member_identity(archive, info, can_hash) for info in selected]
    nested = []
    if depth < 2 and len(members) <= 100:
        for info in selected:
            if not info.filename.lower().endswith('.zip') or info.file_size > 32 * 1024 * 1024:
                continue
            with zipfile.ZipFile(io.BytesIO(archive.read(info))) as child:
                nested.append({'path': info.filename, **read_zip(child, info.filename, depth + 1)})
    if nested:
        result['nestedZipFiles'] = nested
    return result


def run_windows_reader(kind, path):
    reader = Path(__file__).with_name('read-windows-package.ps1')
    run = subprocess.run(
        ['powershell.exe', '-NoProfile', '-File', str(reader), '-Kind', kind, '-Path', str(path)],
        capture_output=True, check=True, text=True, encoding='cp1252', timeout=60,
    )
    return json.loads(run.stdout)


def read_setup(path, root, scratch):
    with path.open('rb') as stream:
        dos_header = stream.read(64)
        stream.seek(struct.unpack_from('<I', dos_header, 60)[0])
        pe_header = stream.read(26)
    if dos_header[:2] != b'MZ' or pe_header[:4] != b'PE\0\0':
        raise ValueError(f'Unrecognized executable header: {path}')

    with zipfile.ZipFile(path) as archive:
        config = configparser.ConfigParser(interpolation=None)
        config.optionxform = str
        config.read_string(archive.read('Install.ini').decode('cp1252').replace('\r', ''))
        app_package = config['INSTALL']['INSTALLPROGRAM'].replace('\\', '/')
        temp_path = scratch / PurePosixPath(app_package).name
        with archive.open(app_package) as source, temp_path.open('wb') as target:
            shutil.copyfileobj(source, target)
        return {
            **identity(path, root),
            'peMachine': f'0x{struct.unpack_from("<H", pe_header, 4)[0]:04x}',
            'peMagic': f'0x{struct.unpack_from("<H", pe_header, 24)[0]:04x}',
            'embeddedZip': read_zip(archive, path.name),
            'installIni': {section: dict(config[section]) for section in config.sections()},
            'primaryMsi': run_windows_reader('Msi', temp_path),
        }


def read_rar(path, root, seven_zip):
    if not seven_zip.is_file():
        return {**identity(path, root), 'error': 'Installed 7-Zip path unavailable'}

    result = subprocess.run(
        [str(seven_zip), 'l', '-slt', '-sccUTF-8', '--', str(path)],
        check=True, capture_output=True, encoding='utf-8', timeout=45,
    )
    header, payload = result.stdout.split('----------\n', maxsplit=1)
    archive_type = next(line.removeprefix('Type = ') for line in header.splitlines()
                        if line.startswith('Type = '))
    records = [dict(line.split(' = ', 1) for line in record.splitlines() if ' = ' in line)
               for record in payload.split('\n\n') if record.strip()]
    files = [entry for entry in records if entry.get('Folder') == '-']
    return {
        **identity(path, root), 'type': archive_type, 'files': len(files),
        'expandedBytes': sum(int(entry.get('Size', '0')) for entry in files),
        'extensions': dict(sorted(Counter(
            PurePosixPath(entry['Path'].replace('\\', '/')).suffix.lower() or '(none)'
            for entry in files
        ).items())),
        'selection': 'First-level compiled Access applications',
        'members': [entry for entry in files
                    if PurePosixPath(entry['Path'].replace('\\', '/')).name.lower() in CORE_FILES
                    and '/' not in entry['Path'].replace('\\', '/')],
    }


def read_jar(path, root):
    with zipfile.ZipFile(path) as archive:
        manifest_text = archive.read('META-INF/MANIFEST.MF').decode('utf-8')
        manifest = dict(line.split(': ', 1) for line in manifest_text.replace('\r\n ', '')
                        .replace('\n ', '').splitlines() if ': ' in line)
        classes = sorted(name.removesuffix('.class').replace('/', '.') for name in archive.namelist()
                         if name.endswith('.class') and '$' not in name)
        return {**identity(path, root), 'manifest': manifest, 'classes': classes}


def inspect(root, seven_zip):
    historical = sorted(path for path in root.glob('ACTUALIZARE*') if path.is_dir())
    kit_paths = [root, root / 'Archives for install', root / 'dist', root / 'lib', *historical]
    zips = []
    rars = []
    for directory in kit_paths:
        for path in sorted(directory.glob('*.zip')):
            with zipfile.ZipFile(path) as archive:
                zips.append({**identity(path, root), **read_zip(archive, path.name)})
        for path in sorted(directory.glob('*.rar')):
            rars.append(read_rar(path, root, seven_zip))

    bulk = root / 'GRAFIX BULK INSTALL'
    with tempfile.TemporaryDirectory(prefix='grafix-setup-inspect-') as temp_dir:
        setups = [read_setup(path, root, Path(temp_dir)) for path in sorted(bulk.glob('Setup*.exe'))]
    extra_installer = bulk / 'GrafixSoft10.exe'
    markers = {}
    for path in (extra_installer, root / 'unins000.exe'):
        data = path.read_bytes()
        markers[path.relative_to(root).as_posix()] = {
            **identity(path, root),
            'innoSetupAsciiOffset': data.find(b'Inno Setup'),
            'innoSetupUtf16leOffset': data.find('Inno Setup'.encode('utf-16le')),
        }

    return {
        'sourceRoot': root.as_posix(),
        'scope': 'Static archive, package, shortcut and helper metadata. No installers or applications executed.',
        'localCoreFiles': [identity(path, root) for path in sorted(root.iterdir())
                           if path.is_file() and path.name.lower() in CORE_FILES],
        'shortcuts': run_windows_reader('Shortcuts', root),
        'installers': setups,
        'installerMarkers': markers,
        'zipArchives': zips,
        'rarArchives': rars,
        'javaHelpers': [read_jar(root / name, root) for name in JARS],
        'unexpanded': ['Operational data archives', 'Inno Setup payloads',
                       'Access Runtime MSI tables and product CAB contents'],
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--seven-zip', type=Path, default=Path('C:/Program Files/7-Zip/7z.exe'))
    args = parser.parse_args()
    result = inspect(args.root.resolve(), args.seven_zip)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
