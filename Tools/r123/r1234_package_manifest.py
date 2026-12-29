# -*- coding: utf-8 -*-
"""Generate manifest.json and SHA256SUMS.txt for the R12.3.4 review package."""
import hashlib
import json
import os
import sys


def sha256(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for b in iter(lambda: f.read(1 << 20), b''):
            h.update(b)
    return h.hexdigest()


def main():
    root = sys.argv[1]
    entries = []
    total = 0
    for base, dirs, files in os.walk(root):
        dirs[:] = sorted(d for d in dirs if d not in ('__pycache__',))
        for name in sorted(files):
            if name in ('manifest.json', 'SHA256SUMS.txt'):
                continue
            p = os.path.join(base, name)
            rel = os.path.relpath(p, root).replace('\\', '/')
            size = os.path.getsize(p)
            total += size
            entries.append({'path': rel, 'bytes': size, 'sha256': sha256(p)})
    manifest = {'schema': 'r1234-review-package-1', 'files': len(entries), 'total_bytes': total, 'entries': entries}
    with open(os.path.join(root, 'manifest.json'), 'w', encoding='utf-8') as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    with open(os.path.join(root, 'SHA256SUMS.txt'), 'w', encoding='utf-8', newline='\n') as f:
        for e in entries:
            f.write('%s  %s\n' % (e['sha256'], e['path']))
    print(json.dumps({'files': len(entries), 'total_bytes': total, 'mib': round(total / 1048576.0, 2)}, ensure_ascii=False))


if __name__ == '__main__':
    main()
