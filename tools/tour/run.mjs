// Runs capture.js in a real browser. tour.ps1 starts the site first and says where it saves its emails (TOUR_MAIL).
import { chromium } from 'playwright';
import { createServer } from 'node:http';
import { readFile, readdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const mailFolder = process.env.TOUR_MAIL;
if (!mailFolder) throw new Error('Set TOUR_MAIL to the folder the site saves its emails in, or run tour.ps1.');

// The saved emails, served as a folder listing so the tour opens them the way a browser would.
const server = createServer(async (request, response) => {
    const name = decodeURIComponent(new URL(request.url, 'http://localhost').pathname.slice(1));
    if (name === '') {
        const files = (await readdir(mailFolder).catch(() => [])).filter(f => f.endsWith('.html'));
        response.setHeader('content-type', 'text/html; charset=utf-8');
        response.end(files.map(f => `<a href="${encodeURIComponent(f)}">${f}</a>`).join('\n'));
        return;
    }

    // Only a file straight in the folder, never a path out of it.
    if (name.includes('/') || name.includes('\\') || !name.endsWith('.html')) {
        response.statusCode = 404;
        response.end();
        return;
    }

    try {
        response.setHeader('content-type', 'text/html; charset=utf-8');
        response.end(await readFile(path.join(mailFolder, name)));
    } catch {
        response.statusCode = 404;
        response.end();
    }
}).listen(5397, '127.0.0.1');

globalThis.TOUR = { base: 'http://localhost:5399', mail: 'http://127.0.0.1:5397', out: path.resolve(here, '../../docs/tour') };
const capture = (0, eval)(await readFile(path.join(here, 'capture.js'), 'utf8'));
const browser = await chromium.launch();
try {
    const page = await browser.newPage();
    for (const line of await capture(page)) console.log(line);
} finally {
    await browser.close();
    server.close();
}
