# -*- coding: utf-8 -*-
import hashlib, io, os, sys

root = sys.argv[1]
sums = {}
for line in io.open(os.path.join(root, 'SHA256SUMS.txt'), encoding='utf-8'):
    line = line.strip()
    if not line:
        continue
    h, rel = line.split('  ', 1)
    sums[rel] = h
bad = []
total = 0
n = 0
for b, _, fs in os.walk(root):
    for fn in fs:
        p = os.path.join(b, fn)
        rel = os.path.relpath(p, root).replace(os.sep, '/')
        total += os.path.getsize(p)
        n += 1
        if fn == 'SHA256SUMS.txt':
            continue
        hh = hashlib.sha256(open(p, 'rb').read()).hexdigest()
        if sums.get(rel) != hh:
            bad.append(rel)
print('files', n, 'bytes', total, 'listed', len(sums), 'mismatch', len(bad), bad[:5])
