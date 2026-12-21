"""Writes the image corpus of the image decoding goldens into the folder of this script.

Every picture is made here from one pattern, so the corpus holds no image of anyone else. PNG, TGA, BMP, PCX, PSD and DDS
files are written byte by byte below; JPEG and GIF files are written with Pillow. The committed files are the fixture:
run this again only to add a file, and commit only the new file, because another Pillow or zlib version may write
other bytes for the old ones.

Usage: python3 make-corpus.py
"""

import io
import os
import struct
import zlib

from PIL import Image

WIDTH, HEIGHT = 13, 10
FOLDER = os.path.dirname(os.path.abspath(__file__))
ALPHAS = [255, 192, 128, 64, 0]


def pixel(x, y, width=WIDTH, height=HEIGHT):
    """The pattern: red rises along X, green along Y, blue repeats diagonally, alpha steps through five levels."""
    r = x * 255 // (width - 1)
    g = y * 255 // (height - 1)
    b = ((x + y) * 37) % 256
    a = ALPHAS[(x + 2 * y) % 5]
    return r, g, b, a


def rows(width=WIDTH, height=HEIGHT):
    return [[pixel(x, y, width, height) for x in range(width)] for y in range(height)]


def gray(p):
    return (p[0] * 3 + p[1] * 6 + p[2]) // 10


def palette_of(pixels):
    """A palette of the distinct colors in order of first use, and the index of every pixel."""
    palette, indices = [], []
    for row in pixels:
        line = []
        for p in row:
            if p not in palette:
                palette.append(p)
            line.append(palette.index(p))
        indices.append(line)
    return palette, indices


def write(name, data):
    with open(os.path.join(FOLDER, name), "wb") as file:
        file.write(data)


# PNG

def png_chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)


def png(color_type, bit_depth, scanlines, extra_chunks=(), width=WIDTH, height=HEIGHT):
    header = struct.pack(">IIBBBBB", width, height, bit_depth, color_type, 0, 0, 0)
    raw = b"".join(b"\x00" + line for line in scanlines)
    body = png_chunk(b"IHDR", header)
    for kind, data in extra_chunks:
        body += png_chunk(kind, data)
    body += png_chunk(b"IDAT", zlib.compress(raw, 9)) + png_chunk(b"IEND", b"")
    return b"\x89PNG\r\n\x1a\n" + body


def gama(gamma):
    return (b"gAMA", struct.pack(">I", gamma))


def write_pngs():
    pixels = rows()
    rgba = [bytes(c for p in row for c in p) for row in pixels]
    rgb = [bytes(c for p in row for c in p[:3]) for row in pixels]
    gray8 = [bytes(gray(p) for p in row) for row in pixels]
    gray_alpha = [bytes(c for p in row for c in (gray(p), p[3])) for row in pixels]
    rgb16 = [b"".join(struct.pack(">HHH", p[0] * 257, p[1] * 257 ^ (x % 3), p[2] * 257) for x, p in enumerate(row)) for row in pixels]
    palette, indices = palette_of(pixels)

    write("png-rgba8.png", png(6, 8, rgba))
    write("png-rgb8.png", png(2, 8, rgb))
    write("png-rgb8-gama45455.png", png(2, 8, rgb, [gama(45455)]))
    write("png-rgb8-gama100000.png", png(2, 8, rgb, [gama(100000)]))
    write("png-rgba8-gama100000.png", png(6, 8, rgba, [gama(100000)]))
    write("png-gray8.png", png(0, 8, gray8))
    write("png-gray-alpha8.png", png(4, 8, gray_alpha))
    write("png-rgb16.png", png(2, 16, rgb16))
    write("png-palette-trns.png", png(3, 8, [bytes(line) for line in indices], [
        (b"PLTE", bytes(c for p in palette for c in p[:3])),
        (b"tRNS", bytes(p[3] for p in palette))]))


# TGA

def tga_header(image_type, depth, descriptor, colormap=None, width=WIDTH, height=HEIGHT):
    if colormap is None:
        return struct.pack("<BBBHHBHHHHBB", 0, 0, image_type, 0, 0, 0, 0, 0, width, height, depth, descriptor)
    return struct.pack("<BBBHHBHHHHBB", 0, 1, image_type, 0, colormap, 24, 0, 0, width, height, depth, descriptor)


def tga_rle(pixel_bytes):
    """Run-length packets: a run of equal pixels is one packet, anything else goes out as raw packets."""
    out, i = bytearray(), 0
    while i < len(pixel_bytes):
        run = 1
        while i + run < len(pixel_bytes) and run < 128 and pixel_bytes[i + run] == pixel_bytes[i]:
            run += 1
        if run > 1:
            out += bytes([0x80 | (run - 1)]) + pixel_bytes[i]
            i += run
            continue
        start = i
        while i < len(pixel_bytes) and i - start < 128 and (i + 1 >= len(pixel_bytes) or pixel_bytes[i + 1] != pixel_bytes[i]):
            i += 1
        if i == start:
            i += 1
        out += bytes([i - start - 1]) + b"".join(pixel_bytes[start:i])
    return bytes(out)


def write_tgas():
    pixels = rows()
    bottom_up = list(reversed(pixels))
    bgr = b"".join(bytes((p[2], p[1], p[0])) for row in bottom_up for p in row)
    bgra_top = [bytes((p[2], p[1], p[0], p[3])) for row in pixels for p in row]
    # Equal neighbours, so the RLE file has run packets as well as raw ones.
    banded = [[pixel(x // 4 * 4, y // 2 * 2) for x in range(WIDTH)] for y in range(HEIGHT)]
    bgra_banded = [bytes((p[2], p[1], p[0], p[3])) for row in reversed(banded) for p in row]
    gray_bottom_up = bytes(gray(p) for row in bottom_up for p in row)
    palette, indices = palette_of(pixels)

    write("tga-rgb24.tga", tga_header(2, 24, 0) + bgr)
    write("tga-rgba32-top.tga", tga_header(2, 32, 0x28) + b"".join(bgra_top))
    write("tga-rgba32-rle.tga", tga_header(10, 32, 0x08) + tga_rle(bgra_banded))
    write("tga-gray8.tga", tga_header(3, 8, 0) + gray_bottom_up)
    write("tga-palette8.tga", tga_header(1, 8, 0, colormap=len(palette))
          + bytes(c for p in palette for c in (p[2], p[1], p[0]))
          + bytes(i for line in reversed(indices) for i in line))


# BMP

def bmp(bits, pixel_rows, palette=b"", top_down=False, width=WIDTH, height=HEIGHT):
    stride = (width * bits + 31) // 32 * 4
    data = b"".join(line.ljust(stride, b"\x00") for line in pixel_rows)
    offset = 14 + 40 + len(palette)
    info = struct.pack("<IiiHHIIiiII", 40, width, -height if top_down else height, 1, bits, 0, len(data), 2835, 2835,
                       len(palette) // 4, 0)
    return struct.pack("<2sIHHI", b"BM", offset + len(data), 0, 0, offset) + info + palette + data


def write_bmps():
    pixels = rows()
    bottom_up = list(reversed(pixels))
    palette, indices = palette_of(pixels)

    write("bmp-rgb24.bmp", bmp(24, [bytes(c for p in row for c in (p[2], p[1], p[0])) for row in bottom_up]))
    write("bmp-rgb24-top-down.bmp", bmp(24, [bytes(c for p in row for c in (p[2], p[1], p[0])) for row in pixels], top_down=True))
    write("bmp-bgra32.bmp", bmp(32, [bytes(c for p in row for c in (p[2], p[1], p[0], p[3])) for row in bottom_up]))
    write("bmp-palette8.bmp", bmp(8, [bytes(line) for line in reversed(indices)],
                                  palette=b"".join(bytes((p[2], p[1], p[0], 0)) for p in palette)))


# PCX

def pcx_rle(line):
    out, i = bytearray(), 0
    while i < len(line):
        run = 1
        while i + run < len(line) and run < 63 and line[i + run] == line[i]:
            run += 1
        if run > 1 or line[i] >= 0xC0:
            out += bytes([0xC0 | run, line[i]])
        else:
            out.append(line[i])
        i += run
    return bytes(out)


def pcx(planes, plane_rows, palette=None, width=WIDTH, height=HEIGHT):
    bytes_per_line = (width + 1) // 2 * 2
    header = struct.pack("<BBBBHHHHHH48sBBHHHH54s", 0x0A, 5, 1, 8, 0, 0, width - 1, height - 1, 72, 72, b"", 0,
                         planes, bytes_per_line, 1, 0, 0, b"")
    data = b"".join(pcx_rle(plane.ljust(bytes_per_line, b"\x00")) for planes_of_row in plane_rows for plane in planes_of_row)
    tail = b"" if palette is None else b"\x0c" + palette.ljust(768, b"\x00")
    return header + data + tail


def write_pcxs():
    pixels = rows()
    palette, indices = palette_of(pixels)

    write("pcx-palette8.pcx", pcx(1, [[bytes(line)] for line in indices], palette=bytes(c for p in palette for c in p[:3])))
    write("pcx-rgb24.pcx", pcx(3, [[bytes(p[channel] for p in row) for channel in range(3)] for row in pixels]))


# PSD

def packbits(line):
    out, i = bytearray(), 0
    while i < len(line):
        run = 1
        while i + run < len(line) and run < 128 and line[i + run] == line[i]:
            run += 1
        if run > 1:
            out += bytes([257 - run, line[i]])
            i += run
            continue
        start = i
        while i < len(line) and i - start < 128 and (i + 1 >= len(line) or line[i + 1] != line[i]):
            i += 1
        if i == start:
            i += 1
        out += bytes([i - start - 1]) + line[start:i]
    return bytes(out)


def psd(channels, rle, pixels, flat=False):
    """A PSD file without layers. A flat file has empty resource and layer sections; the others have a resolution resource and
    empty layer and global mask sections, as image editors write them."""
    header = b"8BPS" + struct.pack(">H6xHIIHH", 1, channels, HEIGHT, WIDTH, 8, 3)
    if flat:
        sections = struct.pack(">III", 0, 0, 0)
    else:
        resolution = struct.pack(">IHHIHH", 72 << 16, 1, 1, 72 << 16, 1, 1)
        resources = b"8BIM" + struct.pack(">H", 0x03ED) + b"\x00\x00" + struct.pack(">I", len(resolution)) + resolution
        layers = struct.pack(">II", 0, 0)
        sections = struct.pack(">I", 0) + struct.pack(">I", len(resources)) + resources + struct.pack(">I", len(layers)) + layers
    planes = [[bytes(p[channel] for p in row) for row in pixels] for channel in range(channels)]
    if not rle:
        return header + sections + struct.pack(">H", 0) + b"".join(line for plane in planes for line in plane)
    packed = [[packbits(line) for line in plane] for plane in planes]
    counts = b"".join(struct.pack(">H", len(line)) for plane in packed for line in plane)
    return header + sections + struct.pack(">H", 1) + counts + b"".join(line for plane in packed for line in plane)


def write_psds():
    pixels = rows()
    banded = [[pixel(x // 4 * 4, y) for x in range(WIDTH)] for y in range(HEIGHT)]

    write("psd-rgb8.psd", psd(3, False, pixels))
    write("psd-rgba8-rle.psd", psd(4, True, banded))
    write("psd-rgb8-flat.psd", psd(3, False, pixels, flat=True))


# DDS

def dds_header(width, height, pitch_flag, pitch, pixel_format):
    flags = 0x1 | 0x2 | 0x4 | 0x1000 | pitch_flag
    return b"DDS " + struct.pack("<7I44x", 124, flags, height, width, pitch, 0, 0) + pixel_format + struct.pack("<5I", 0x1000, 0, 0, 0, 0)


def rgb_format(bits, masks, alpha):
    flags = 0x40 | (0x1 if alpha else 0)
    return struct.pack("<8I", 32, flags, 0, bits, *masks)


def fourcc_format(code):
    return struct.pack("<II4s5I", 32, 0x4, code, 0, 0, 0, 0, 0)


def rgb565(p):
    return ((p[0] >> 3) << 11) | ((p[1] >> 2) << 5) | (p[2] >> 3)


def color_block(block_x, block_y, three_colors):
    """Two end colors from the pattern and an index for every texel; with three_colors the block uses the mode with a transparent index."""
    a = rgb565(pixel(block_x * 4, block_y * 4, 16, 12))
    b = rgb565(pixel(block_x * 4 + 3, block_y * 4 + 3, 16, 12)) ^ 0x0841
    if a == b:
        b ^= 0x0020
    color0, color1 = (min(a, b), max(a, b)) if three_colors else (max(a, b), min(a, b))
    indices = 0
    for texel in range(16):
        indices |= ((texel + texel // 4 + block_x + block_y) % 4) << (2 * texel)
    return struct.pack("<HHI", color0, color1, indices)


def alpha_block(block_x, block_y):
    alpha0, alpha1 = 240 - block_x * 30, 16 + block_y * 40
    indices = 0
    for texel in range(16):
        indices |= ((texel * 3 + block_x) % 8) << (3 * texel)
    return struct.pack("<BB", alpha0, alpha1) + indices.to_bytes(6, "little")


def write_ddss():
    pixels = rows()
    bgra = b"".join(bytes((p[2], p[1], p[0], p[3])) for row in pixels for p in row)
    bgr = b"".join(bytes((p[2], p[1], p[0])) for row in pixels for p in row)
    width, height = 16, 12
    blocks = [(x, y) for y in range(height // 4) for x in range(width // 4)]
    dxt1 = b"".join(color_block(x, y, three_colors=(x + y) % 3 == 0) for x, y in blocks)
    dxt5 = b"".join(alpha_block(x, y) + color_block(x, y, three_colors=False) for x, y in blocks)

    write("dds-bgra8.dds", dds_header(WIDTH, HEIGHT, 0x8, WIDTH * 4,
                                      rgb_format(32, (0x00FF0000, 0x0000FF00, 0x000000FF, 0xFF000000), True)) + bgra)
    write("dds-bgr8.dds", dds_header(WIDTH, HEIGHT, 0x8, WIDTH * 3, rgb_format(24, (0xFF0000, 0xFF00, 0xFF, 0), False)) + bgr)
    write("dds-dxt1.dds", dds_header(width, height, 0x80000, len(dxt1), fourcc_format(b"DXT1")) + dxt1)
    write("dds-dxt5.dds", dds_header(width, height, 0x80000, len(dxt5), fourcc_format(b"DXT5")) + dxt5)


# JPEG and GIF

def pillow_image(mode="RGB"):
    image = Image.new("RGBA", (WIDTH, HEIGHT))
    image.putdata([p for row in rows() for p in row])
    return image.convert(mode)


def saved(image, **options):
    stream = io.BytesIO()
    image.save(stream, **options)
    return stream.getvalue()


def write_jpegs_and_gifs():
    rgb = pillow_image()

    write("jpeg-420-q90.jpg", saved(rgb, format="JPEG", quality=90, subsampling=2))
    write("jpeg-444-q95.jpg", saved(rgb, format="JPEG", quality=95, subsampling=0))
    write("jpeg-progressive.jpg", saved(rgb, format="JPEG", quality=90, progressive=True))
    write("jpeg-gray.jpg", saved(rgb.convert("L"), format="JPEG", quality=90))

    indexed = rgb.quantize(colors=32, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    write("gif-palette-transparent.gif", saved(indexed, format="GIF", transparency=0))
    second = indexed.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    write("gif-animated.gif", saved(indexed, format="GIF", save_all=True, append_images=[second], duration=100, loop=0))


if __name__ == "__main__":
    write_pngs()
    write_tgas()
    write_bmps()
    write_pcxs()
    write_psds()
    write_ddss()
    write_jpegs_and_gifs()
