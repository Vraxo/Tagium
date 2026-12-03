// Rebuilds assets/tagium-icon.ico from assets/tagium-icon.svg.
// Run this whenever the SVG changes:
//     node assets/generate-ico.mjs
// and commit the regenerated .ico with your change.
//
// Requires Node.js with npm. sharp (librsvg) is installed on demand into a temp dir,
// the same pattern as Tagium.Photino.Blazor/build-tag-graph-vendors.mjs, so no
// dependencies are added to the repo or its projects.
import { execSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';

const sizes = [16, 32, 48, 64, 128, 256];

const scriptDir = fileURLToPath(new URL('.', import.meta.url));
const svgPath = join(scriptDir, 'tagium-icon.svg');
const icoPath = join(scriptDir, 'tagium-icon.ico');

const workDir = mkdtempSync(join(tmpdir(), 'tagium-ico-'));
try {
    console.log('Installing sharp (temporary)...');
    execSync('npm install --no-save --no-package-lock --no-audit --no-fund sharp@0.33.5',
        { cwd: workDir, stdio: 'inherit' });

    const { default: sharp } = await import(join(workDir, 'node_modules', 'sharp', 'lib', 'index.js'));
    const svg = readFileSync(svgPath);

    const images = [];
    for (const size of sizes) {
        // Rasterize well above the target size, then downscale with a good filter.
        const png = await sharp(svg, { density: 384 })
            .resize(size, size, { fit: 'contain', background: { r: 0, g: 0, b: 0, alpha: 0 } })
            .png()
            .toBuffer();
        images.push({ size, png });
        console.log(`  rendered ${size}x${size} (${png.length} bytes)`);
    }

    writeFileSync(icoPath, encodeIco(images));
    console.log(`Wrote ${icoPath}`);
} finally {
    rmSync(workDir, { recursive: true, force: true });
}

// Minimal ICO writer with PNG-compressed entries (supported since Windows Vista).
function encodeIco(images) {
    const header = Buffer.alloc(6);
    header.writeUInt16LE(0, 0);      // reserved
    header.writeUInt16LE(1, 2);      // type: icon
    header.writeUInt16LE(images.length, 4);

    let offset = 6 + images.length * 16;
    const entries = [];
    const blobs = [];
    for (const { size, png } of images) {
        const entry = Buffer.alloc(16);
        entry[0] = size >= 256 ? 0 : size; // 0 means 256
        entry[1] = size >= 256 ? 0 : size;
        entry[2] = 0;               // palette colors (0 = true color)
        entry[3] = 0;               // reserved
        entry.writeUInt16LE(1, 4);  // planes
        entry.writeUInt16LE(32, 6); // bits per pixel
        entry.writeUInt32LE(png.length, 8);
        entry.writeUInt32LE(offset, 12);
        entries.push(entry);
        blobs.push(png);
        offset += png.length;
    }

    return Buffer.concat([header, ...entries, ...blobs]);
}
