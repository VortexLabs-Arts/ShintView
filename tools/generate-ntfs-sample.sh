#!/bin/bash
# Makes the small NTFS drive read by the tests of "Read everything". Needs ntfs-3g and FUSE.
set -euo pipefail
target=$(realpath "$(dirname "$0")/../tests/ShintView.Tests/Samples")/ntfs.img.gz
work=$(mktemp -d)
trap 'mountpoint -q "$work/drive" && fusermount -u "$work/drive"; rm -r "$work"' EXIT
mkdir "$work/drive"
truncate -s 48M "$work/ntfs.img"
mkntfs -F -Q -q -s 512 -c 4096 -L SAMPLE "$work/ntfs.img" 2> /dev/null
ntfs-3g -o compression "$work/ntfs.img" "$work/drive"
cd "$work/drive"

mkdir -p Photos Work Many "Été 日本"
head -c 3000000 /dev/zero > Photos/a.jpg
ln Photos/a.jpg Photos/b.jpg
ln Photos/a.jpg "Été 日本/c.jpg"
head -c 10 /dev/zero > Photos/tiny.txt
truncate -s 500M Work/sparse.bin
printf end >> Work/sparse.bin
ln -s ../Photos Work/link

mkdir Work/packed
setfattr -h -v 0x00080000 -n system.ntfs_attrib Work/packed
yes ShintView | head -c 4000000 > Work/packed/words.txt || true

for index in $(seq 1 1500); do echo "$index" > "Many/file-$index.txt"; done
for index in $(seq 1 3 1500); do rm "Many/file-$index.txt"; done

for index in $(seq 1 600); do echo "$index" | dd of=Work/pieces.bin bs=4096 seek=$((index * 32)) conv=notrunc,sync status=none; done

touch -d '2020-05-06 07:08:09 UTC' Photos/tiny.txt
cd /
fusermount -u "$work/drive"
gzip -9 -n -c "$work/ntfs.img" > "$target"
ls -l "$target"
