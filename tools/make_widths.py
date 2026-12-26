"""Makes widths.bin, the table of character widths that FontWidths reads.

Usage: make_widths.py <folder with the 12 Liberation 2.1.5 .ttf files> <widths.bin>
Needs fontTools. The font files are not part of this repository.

The file is a raw deflate stream of little-endian uint16: the number of characters, the characters in ascending
order, then for each face the width of each character in 1/2048 em (0xFFFF where the face lacks it), the average
width of the face and the width of its empty box.
"""
import os
import struct
import sys
import zlib

from fontTools.ttLib import TTFont

MISSING = 0xFFFF


def main(folder, output):
    # The order of FontWidths: sans, serif, mono; each regular, bold, italic, bold italic
    faces = [TTFont(os.path.join(folder, f"Liberation{family}-{style}.ttf"))
             for family in ("Sans", "Serif", "Mono")
             for style in ("Regular", "Bold", "Italic", "BoldItalic")]
    maps = [face.getBestCmap() for face in faces]
    characters = sorted(set().union(*maps))
    assert characters[-1] < 0x10000 and all(face["head"].unitsPerEm == 2048 for face in faces)

    values = [len(characters), *characters]
    for face, glyphs in zip(faces, maps):
        metrics = face["hmtx"]
        values += [metrics[glyphs[c]][0] if c in glyphs else MISSING for c in characters]
        values += [face["OS/2"].xAvgCharWidth, metrics[".notdef"][0]]

    compressor = zlib.compressobj(9, zlib.DEFLATED, -15)
    data = compressor.compress(struct.pack(f"<{len(values)}H", *values)) + compressor.flush()
    with open(output, "wb") as file:
        file.write(data)
    print(f"{len(characters)} characters, {len(data)} bytes")


if __name__ == "__main__":
    main(*sys.argv[1:])
