// Renders the Key-View orb mark + official Ionity node mark into PNG/ICO assets.
// Usage: node tools/make-icons.mjs <repoRoot>   (requires the `sharp` npm package)
import fs from "node:fs";
import path from "node:path";
import sharp from "sharp";

const root = process.argv[2];
if (!root) {
  console.error("Usage: node tools/make-icons.mjs <repoRoot>");
  process.exit(1);
}

const orbSvg = fs.readFileSync(path.join(root, "assets", "branding", "keyview-orb.svg"));
const nodeSvg = fs.readFileSync(path.join(root, "assets", "branding", "ionity-node-mark-transparent.svg"));

const sizes = [16, 24, 32, 48, 64, 128, 256, 512, 1024];
const brandDir = path.join(root, "assets", "branding");
const appAssets = path.join(root, "src", "KeyView.App", "Assets");
const siteBranding = path.join(root, "site", "assets", "branding");
fs.mkdirSync(appAssets, { recursive: true });
fs.mkdirSync(siteBranding, { recursive: true });

const buffers = new Map();
for (const size of sizes) {
  const buf = await sharp(orbSvg, { density: 384 }).resize(size, size).png().toBuffer();
  buffers.set(size, buf);
  if (size >= 64) {
    fs.writeFileSync(path.join(brandDir, `keyview-orb-${size}.png`), buf);
    fs.writeFileSync(path.join(siteBranding, `keyview-orb-${size}.png`), buf);
  }
}

// App assets
fs.writeFileSync(path.join(appAssets, "keyview-orb-64.png"), buffers.get(64));

// ICO container (PNG-compressed entries)
function buildIco(entries) {
  const header = Buffer.alloc(6);
  header.writeUInt16LE(0, 0);
  header.writeUInt16LE(1, 2);
  header.writeUInt16LE(entries.length, 4);
  const dir = Buffer.alloc(16 * entries.length);
  let offset = 6 + dir.length;
  entries.forEach(({ size, buf }, i) => {
    const o = i * 16;
    dir.writeUInt8(size >= 256 ? 0 : size, o);
    dir.writeUInt8(size >= 256 ? 0 : size, o + 1);
    dir.writeUInt8(0, o + 2);
    dir.writeUInt8(0, o + 3);
    dir.writeUInt16LE(1, o + 4);
    dir.writeUInt16LE(32, o + 6);
    dir.writeUInt32LE(buf.length, o + 8);
    dir.writeUInt32LE(offset, o + 12);
    offset += buf.length;
  });
  return Buffer.concat([header, dir, ...entries.map((e) => e.buf)]);
}
const icoSizes = [16, 24, 32, 48, 64, 128, 256];
const ico = buildIco(icoSizes.map((size) => ({ size, buf: buffers.get(size) })));
fs.writeFileSync(path.join(appAssets, "keyview.ico"), ico);
fs.writeFileSync(path.join(brandDir, "keyview.ico"), ico);
fs.writeFileSync(path.join(root, "site", "favicon.ico"), ico);

// Official Ionity node mark (from index.ionity.co.za/assets/official) for the app header
const nodePng = await sharp(nodeSvg, { density: 384 }).resize(128, 128).png().toBuffer();
fs.writeFileSync(path.join(appAssets, "ionity-node-mark.png"), nodePng);

// Site favicon (SVG)
fs.writeFileSync(path.join(root, "site", "favicon.svg"), orbSvg);

console.log("icons written:", sizes.join(", "), "+ ico + node mark");
