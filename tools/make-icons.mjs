// Renders the Key-View orb mark + official Ionity node mark into PNG/ICO assets and the Linux icon pack.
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
const iconPack = path.join(root, "assets", "icon-pack");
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
  // Full Linux hicolor icon pack (every size as its own PNG)
  const hicolor = path.join(iconPack, "hicolor", `${size}x${size}`, "apps");
  fs.mkdirSync(hicolor, { recursive: true });
  fs.writeFileSync(path.join(hicolor, "keyview.png"), buf);
}
fs.copyFileSync(path.join(iconPack, "hicolor", "64x64", "apps", "keyview.png"), path.join(appAssets, "keyview-orb-64.png"));

// App assets
fs.writeFileSync(path.join(appAssets, "keyview-orb-64.png"), buffers.get(64));

// Multi-resolution ICO (PNG-compressed entries)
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
fs.writeFileSync(path.join(iconPack, "keyview.ico"), ico);

// Official Ionity node mark (from index.ionity.co.za/assets/official) for the app header
const nodePng = await sharp(nodeSvg, { density: 384 }).resize(128, 128).png().toBuffer();
fs.writeFileSync(path.join(appAssets, "ionity-node-mark.png"), nodePng);

// Scalable + symbolic icon for Linux desktops
fs.mkdirSync(path.join(iconPack, "hicolor", "scalable", "apps"), { recursive: true });
fs.writeFileSync(path.join(iconPack, "hicolor", "scalable", "apps", "keyview.svg"), orbSvg);
fs.mkdirSync(path.join(iconPack, "hicolor", "symbolic", "apps"), { recursive: true });
fs.writeFileSync(
  path.join(iconPack, "hicolor", "symbolic", "apps", "keyview-symbolic.svg"),
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" role="img" aria-label="Key-View">
  <circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="3.2" stroke-dasharray="2 2"/>
  <ellipse cx="12" cy="12" rx="9" ry="3.6" transform="rotate(28 12 12)" opacity="0.65"/>
  <circle cx="12" cy="10.4" r="2.6"/><path d="M10.6 12.4h2.8l1 4.6h-4.8z"/><circle cx="20" cy="6.2" r="1" fill="currentColor" stroke="none"/>
</svg>
`
);
fs.writeFileSync(path.join(root, "site", "favicon.svg"), orbSvg);

console.log("icons written:", sizes.join(", "), "+ ico + node mark + linux hicolor icon pack (png + svg + symbolic)");
