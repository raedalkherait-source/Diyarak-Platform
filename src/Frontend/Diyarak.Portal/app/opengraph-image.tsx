import { readFile } from "node:fs/promises";
import { join } from "node:path";
import { ImageResponse } from "next/og";

export const alt = "ديارك — عقارات سوريا للبيع والإيجار";
export const size = { width: 1200, height: 630 };
export const contentType = "image/png";

export default async function OgImage() {
  // Bundled locally so production builds need no network access.
  const cairoBold = await readFile(join(process.cwd(), "app/_fonts/Cairo-Bold.ttf"));

  return new ImageResponse(
    (
      <div
        dir="rtl"
        style={{
          width: "100%",
          height: "100%",
          display: "flex",
          flexDirection: "column",
          alignItems: "center",
          justifyContent: "center",
          background: "linear-gradient(135deg, #0f6b5c 0%, #0a4d42 100%)",
          color: "#fff",
          fontFamily: "Cairo",
        }}
      >
        <div style={{ fontSize: 72, fontWeight: 700, marginBottom: 16, display: "flex" }}>ديارك</div>
        {/* Satori has no bidi support, so RTL word order is laid out explicitly. */}
        <div style={{ fontSize: 32, opacity: 0.9, display: "flex", flexDirection: "row-reverse", gap: 0 }}>
          {"عقارات سوريا للبيع والإيجار".split(" ").map((word) => (
            <span key={word}>{word}</span>
          ))}
        </div>
        <div
          style={{
            marginTop: 40,
            fontSize: 20,
            opacity: 0.7,
            display: "flex",
          }}
        >
          diyarak.app
        </div>
      </div>
    ),
    {
      ...size,
      fonts: [
        {
          name: "Cairo",
          data: cairoBold,
          style: "normal",
          weight: 700,
        },
      ],
    },
  );
}
