"""Package the tested Release build for Jellyfin's plugin catalog."""
from pathlib import Path
from datetime import datetime, timezone
import hashlib
import json
import os
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
out = root / 'dist'
out.mkdir(exist_ok=True)
project = ET.parse(root / 'src/Jellyfin.Plugin.Pinyin.csproj')
version = project.findtext('./PropertyGroup/Version')
assert version and version.count('.') == 3
abi = project.find(".//PackageReference[@Include='Jellyfin.Controller']").get('Version') + '.0'
repo = os.environ.get('GITHUB_REPOSITORY', 'MangataL/jellyfin-plugin-pinyin')
archive = out / f'Pinyin_{version}.zip'
build = root / 'src/bin/Release/net10.0'
with ZipFile(archive, 'w', ZIP_DEFLATED) as z:
    for path in (build / 'Jellyfin.Plugin.Pinyin.dll', build / 'ToolGood.Words.Pinyin.dll', root / 'ToolGood.LICENSE'):
        z.write(path, path.name)
data = archive.read_bytes()
manifest = [{
    'guid': 'dadb48a3-a8eb-4cde-a09c-e65cf16ef507',
    'name': 'Pinyin', 'category': 'General', 'owner': repo.split('/')[0],
    'overview': '电影和剧集的中文拼音排序',
    'description': '支持全拼、首字母、自定义词典和排序恢复。请先在插件设置中选择媒体库。',
    'versions': [{
        'version': version, 'targetAbi': abi,
        'changelog': f'https://github.com/{repo}/releases/tag/v{version}',
        'sourceUrl': f'https://github.com/{repo}/releases/download/v{version}/{archive.name}',
        'checksum': hashlib.md5(data).hexdigest(),
        'timestamp': datetime.now(timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')
    }]
}]
(out / 'manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
(out / 'SHA256SUMS').write_text(f'{hashlib.sha256(data).hexdigest()}  {archive.name}\n')
print(archive.name, hashlib.sha256(data).hexdigest())
