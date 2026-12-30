"""Рисует assets/fun.ico: розовая капающая краска. Только стандартная библиотека."""
import math, os, struct, zlib

def png(n):
    raw = bytearray()
    for y in range(n):
        raw.append(0)
        for x in range(n):
            r = g = b = a = 0
            for sx in (.17, .5, .83):
                for sy in (.17, .5, .83):
                    u, v = (x + sx) / n * 64, (y + sy) / n * 64
                    hit = ((u - 32) / 29) ** 2 + ((v - 20) / 17) ** 2 < 1
                    for cx, end, w in ((14, 52, 5), (30, 42, 4.5), (47, 56, 5.5)):
                        hit |= abs(u - cx) < w and 18 < v < end or math.hypot(u - cx, v - end) < w
                    if hit:
                        shine = math.hypot((u - 21) / 9, (v - 12) / 4.5) < 1
                        k = 1 - v / 130
                        c = (255, 255, 255) if shine else (255 * k, 40 * k + 20, 150 * k + 30)
                        r += c[0]; g += c[1]; b += c[2]; a += 1
            raw += bytes((int(r / a), int(g / a), int(b / a), a * 255 // 9)) if a else b"\0\0\0\0"
    def part(t, d): return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    return b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", n, n, 8, 6, 0, 0, 0)) + part(b"IDAT", zlib.compress(bytes(raw), 9)) + part(b"IEND", b"")

sizes = [16, 32, 48, 256]
data = [png(n) for n in sizes]
out = struct.pack("<HHH", 0, 1, len(sizes)); pos = 6 + 16 * len(sizes)
for n, d in zip(sizes, data):
    out += struct.pack("<BBBBHHII", n % 256, n % 256, 0, 0, 1, 32, len(d), pos); pos += len(d)
path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "fun.ico")
with open(path, "wb") as f:
    f.write(out + b"".join(data))
