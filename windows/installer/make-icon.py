"""Build the original Asistent Grafix mark as a PNG and Windows ICO."""

from pathlib import Path
import struct
import zlib


ASSETS = Path(__file__).resolve().parent.parent / "src" / "Assets"
SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)
PAPER = ((69, 47), (143, 47), (172, 76), (172, 189), (69, 189))
FOLD = ((143, 47), (143, 76), (172, 76))
CHECK = ((155, 173), (167, 185), (190, 161))


def rounded(x, y, left, top, right, bottom, radius):
    nearest_x = max(left + radius, min(right - radius, x))
    nearest_y = max(top + radius, min(bottom - radius, y))
    return (x - nearest_x) ** 2 + (y - nearest_y) ** 2 <= radius ** 2


def polygon(x, y, vertices):
    # The two document polygons are convex and consistently wound.
    edges = zip(vertices, vertices[1:] + vertices[:1])
    turns = [(bx - ax) * (y - ay) - (by - ay) * (x - ax) for (ax, ay), (bx, by) in edges]
    return all(value >= 0 for value in turns) or all(value <= 0 for value in turns)


def stroke(x, y, start, end, radius):
    ax, ay = start
    dx, dy = end[0] - ax, end[1] - ay
    fraction = max(0, min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)))
    return (x - ax - fraction * dx) ** 2 + (y - ay - fraction * dy) ** 2 <= radius ** 2


def paint(x, y):
    if not rounded(x, y, 12, 12, 244, 244, 50):
        return None
    teal = (9, 83, 73)
    if 67 <= x <= 175 and 46 <= y <= 190 and polygon(x, y, PAPER):
        teal = (245, 251, 247)
        if x >= 143 and y <= 76 and polygon(x, y, FOLD):
            teal = (178, 215, 201)
        if 85 <= x <= 147 and 86 <= y <= 140 and (
            rounded(x, y, 85, 87, 145, 98, 5)
            or rounded(x, y, 85, 108, 145, 119, 5)
            or rounded(x, y, 85, 129, 128, 140, 5)
        ):
            teal = (40, 113, 101)
    distance = (x - 174) ** 2 + (y - 173) ** 2
    if distance <= 43 ** 2:
        teal = (9, 83, 73)
        if distance <= 35 ** 2:
            teal = (184, 241, 181)
            if stroke(x, y, CHECK[0], CHECK[1], 5.7) or stroke(x, y, CHECK[1], CHECK[2], 5.7):
                teal = (6, 66, 57)
    return teal


def render(size):
    grid = 4 if size <= 64 else 3
    coords = [[256 * (pixel + (sample + 0.5) / grid) / size for sample in range(grid)] for pixel in range(size)]
    raw = bytearray()
    for row in coords:
        raw.append(0)
        for column in coords:
            samples = [color for y in row for x in column if (color := paint(x, y))]
            if samples:
                rgb = [round(sum(color[channel] for color in samples) / len(samples)) for channel in range(3)]
                raw.extend((*rgb, round(255 * len(samples) / (grid * grid))))
            else:
                raw.extend((0, 0, 0, 0))

    def chunk(name, data):
        return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))

    header = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def main():
    ASSETS.mkdir(parents=True, exist_ok=True)
    output = ASSETS / "AsistentGrafix.ico"
    frames = [render(size) for size in SIZES]
    offset = 6 + 16 * len(frames)
    directory = bytearray()
    for size, data in zip(SIZES, frames):
        edge = size if size < 256 else 0
        directory.extend(struct.pack("<BBBBHHII", edge, edge, 0, 0, 1, 32, len(data), offset))
        offset += len(data)
    output.write_bytes(struct.pack("<HHH", 0, 1, len(frames)) + directory + b"".join(frames))
    (ASSETS / "AsistentGrafix.png").write_bytes(frames[-1])


if __name__ == "__main__":
    main()
