import { describe, expect, it } from "vitest";
import { storedZip } from "@/lib/storedZip";

describe("zip archives", () => {
  it("name every file, where it starts, its size and its checksum", () => {
    const zip = Buffer.from(storedZip({ "a.xml": "123456789", "ب/b.xml": "شقة" }));

    const end = zip.length - 22;
    expect(zip.toString("latin1", end, end + 4)).toBe("PK\x05\x06");
    expect(zip.readUInt16LE(end + 10)).toBe(2);
    let at = zip.readUInt32LE(end + 16);
    expect(at + zip.readUInt32LE(end + 12)).toBe(end);

    const files = Array.from({ length: 2 }, () => {
      expect(zip.toString("latin1", at, at + 4)).toBe("PK\x01\x02");
      const [checksum, size, nameLength, start] = [zip.readUInt32LE(at + 16), zip.readUInt32LE(at + 24), zip.readUInt16LE(at + 28), zip.readUInt32LE(at + 42)];
      const name = zip.toString("utf8", at + 46, at + 46 + nameLength);
      // The header before the file repeats what the directory says.
      expect(zip.toString("latin1", start, start + 4)).toBe("PK\x03\x04");
      expect(zip.subarray(start + 4, start + 30).equals(zip.subarray(at + 6, at + 32))).toBe(true);
      at += 46 + nameLength;
      return { name, checksum, text: zip.toString("utf8", start + 30 + nameLength, start + 30 + nameLength + size) };
    });
    expect(at).toBe(end);
    // The published check value of this checksum.
    expect(files[0]).toEqual({ name: "a.xml", checksum: 0xcbf43926, text: "123456789" });
    expect(files[1]).toMatchObject({ name: "ب/b.xml", text: "شقة" });
  });
});
