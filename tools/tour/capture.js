// The site tour: signs in as guests, staff and the owner on a throwaway copy of the site, does what each of them does,
// and saves the steps as GIF frames in docs/tour/frames (make_gifs.py joins them). Run it with tour.ps1, which starts
// that copy and cleans up after. It is one function of a Playwright page, so the runner (run.mjs) and Playwright tools
// can both call it.
async (page) => {
    const config = globalThis.TOUR ?? {
        base: 'http://localhost:5399',
        mail: 'http://127.0.0.1:5397',
        out: 'F:/Engineering/Nile-Spice-Restaurant/docs/tour'
    };
    const log = [];
    const context = page.context();
    const desktop = { width: 1280, height: 800 };
    const phone = { width: 390, height: 844 };
    const owner = { login: 'owner@nilespice.test', password: 'Tour-Owner-2026!' };
    const guestPassword = 'Tour-Guest-2026!';
    const staffPassword = 'Tour-Staff-2026!';

    // ---- Small helpers

    const go = async (path) => {
        await page.goto(config.base + path, { waitUntil: 'networkidle' });
    };
    const settle = () => page.waitForTimeout(350);
    const view = async (selector) => {
        await page.locator(selector).first().evaluate(e => e.scrollIntoView({ block: 'center' }));
    };
    const dismissNotice = async () => {
        await page.locator('[role=status] button').first().click({ timeout: 2000 }).catch(() => {});
    };

    // Every GIF keeps one screen size, so each step is a screenshot of the window as it is.
    const frames = {};
    const frame = async (gif) => {
        frames[gif] = (frames[gif] ?? 0) + 1;
        await settle();
        await page.screenshot({ path: `${config.out}/frames/${gif}/${String(frames[gif]).padStart(2, '0')}.png` });
    };
    const submit = async (form, button) => {
        const target = page.locator(form).locator(button ? `button[type=submit]:has-text("${button}")` : 'button[type=submit]').first();
        await Promise.all([page.waitForLoadState('networkidle'), target.click()]);
        await page.waitForLoadState('networkidle');
    };
    const language = async (code) => {
        await context.addCookies([{ name: '.AspNetCore.Culture', value: `c%3Den%7Cuic%3D${code}`, url: config.base }]);
    };
    const signOut = async () => {
        await context.clearCookies();
        await language('en');
    };
    const signIn = async ({ login, password }, gif) => {
        await signOut();
        await go('/account/sign-in');
        if (gif) await frame(gif);
        await page.fill('#Login', login);
        await page.fill('#Password', password);
        if (gif) await frame(gif);
        await submit('form:has(#Login)');
        if (gif) await frame(gif);
    };
    const register = async (name, email, birthDate, gif) => {
        await signOut();
        await go('/account/register');
        if (gif) await frame(gif);
        await page.fill('#FullName', name);
        await page.fill('#Email', email);
        await page.fill('#Password', guestPassword);
        await page.fill('#ConfirmPassword', guestPassword);
        await page.fill('#BirthDate', birthDate);
        if (gif) await frame(gif);
        await submit('form:has(#FullName)');
        if (gif) await frame(gif);
        log.push(`registered ${email}`);
        return { login: email, password: guestPassword };
    };
    // By the button's place, not its words: some guests rate on the Arabic pages.
    const rate = async (path, stars, comment) => {
        await go(path);
        await page.locator(`form.rate-form input[name=stars][value="${stars}"]`).first().check({ force: true });
        await page.locator('form.rate-form #comment').first().fill(comment);
        await submit('form.rate-form');
    };

    // Days and times in Cairo, the way the booking page counts them: minutes from midnight of the opening day.
    const cairo = (date) => new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Cairo' }).format(date);
    const cairoMinutes = () => {
        const parts = new Intl.DateTimeFormat('en-GB', { timeZone: 'Africa/Cairo', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).formatToParts(new Date());
        return Number(parts.find(p => p.type === 'hour').value) * 60 + Number(parts.find(p => p.type === 'minute').value);
    };
    const today = cairo(new Date());
    const tomorrow = cairo(new Date(Date.now() + 24 * 60 * 60 * 1000));
    const nextSlot = Math.ceil((cairoMinutes() + 1) / 30) * 30;

    const floorLink = (day, time, guests) => `/book?day=${day}&time=${time}&length=120&guests=${guests}`;
    const pickFirstFree = async (time) => {
        const links = await page.$$eval('svg a[href*="pick="]', (as, t) =>
            as.map(a => a.getAttribute('href')).filter(h => h.includes(`time=${t}`)), String(time));
        if (links.length === 0) throw new Error(`No free place at ${time}`);
        await page.goto(new URL(links[0], config.base).href, { waitUntil: 'networkidle' });
    };
    const book = async (day, time, guests, note, gif) => {
        await go(floorLink(day, time, guests));
        if (gif) { await view('svg.floor__map'); await frame(gif); }
        await pickFirstFree(time);
        if (gif) { await view('svg.floor__map'); await frame(gif); }
        if (note) await page.fill('#Note', note);
        if (gif) { await view('#Note'); await frame(gif); }
        await Promise.all([page.waitForURL(/\/bookings\/[A-Za-z0-9]+$/), page.locator('form:has(#Note) button[type=submit]').click()]);
        await page.waitForLoadState('networkidle');
        // On a phone the notice would cover the ticket.
        if (gif && page.viewportSize().width < 600) await dismissNotice();
        if (gif) await frame(gif);
        const code = page.url().split('/bookings/')[1].toUpperCase();
        log.push(`booked ${code} on ${day} at ${time}`);
        return code;
    };

    // The saved emails. The site writes each one as a page in its mail folder.
    const emailAbout = async (code, words = '') => {
        for (let i = 0; i < 20; i++) {
            const listing = await (await page.request.get(config.mail + '/')).text();
            const names = [...listing.matchAll(/href="([^"]+\.html)"/g)].map(m => decodeURIComponent(m[1])).sort().reverse();
            for (const name of names) {
                const html = await (await page.request.get(`${config.mail}/${encodeURIComponent(name)}`)).text();
                if (html.includes(code) && html.includes(words)) return html;
            }
            await page.waitForTimeout(1000);
        }
        throw new Error(`No email about ${code}`);
    };
    const showEmail = async (code, gif, words) => {
        await page.setContent(await emailAbout(code, words), { waitUntil: 'load' });
        await frame(gif);
    };

    // ---- The owner hands the sample staff their passwords, the way a real owner would

    await page.setViewportSize(desktop);
    await signIn(owner);
    const staff = {};
    for (const [role, name] of [['host', 'Salma Fathy'], ['chef', 'Youssef Nabil'], ['manager', 'Mariam Adel']]) {
        await go('/dashboard/users');
        const link = await page.locator(`a:has-text("${name}")`).first().getAttribute('href');
        await go(`${link}/edit`);
        const login = await page.inputValue('#Email');
        await page.fill('#NewPassword', staffPassword);
        await submit('form:has(#NewPassword)');
        staff[role] = { login, password: staffPassword };
    }
    await go('/menu');
    const dishes = [...new Set([...(await page.content()).matchAll(/\/menu\/(\d+)\/reviews/g)].map(m => m[1]))];
    log.push(`dishes ${dishes.length}`);

    // ---- Sample guests. Names and words are samples; nothing here is a real guest.

    await register('Sara Ahmed', 'sara@nilespice.test', '1996-04-12');
    await rate(`/menu/${dishes[0]}/reviews`, 5, 'Generous portion, and still hot when it reached the table.');
    await rate(`/menu/${dishes[2]}/reviews`, 4, 'Perfectly spiced. I would order it again.');
    await rate('/reviews', 5, 'Friendly staff and a lovely view of Tahrir Street.');
    const arriving = await book(today, nextSlot, 2, null);
    const cancelled = await book(tomorrow, 21 * 60, 2, null);

    await register('Karim Mostafa', 'karim@nilespice.test', '1990-09-03');
    await rate(`/menu/${dishes[0]}/reviews`, 4, 'Tastes like home. The crispy onions make it.');
    await rate(`/menu/${dishes[1]}/reviews`, 5, 'Best I have had in Downtown.');
    await book(tomorrow, 19 * 60, 4, 'A birthday, please bring the dessert with a candle.');

    await register('Nour Hassan', 'nour@nilespice.test', '1999-01-27');
    await rate(`/menu/${dishes[1]}/reviews`, 5, 'Rich and silky, with plenty of garlic.');
    await rate('/reviews', 4, 'Busy on Friday night but worth the wait.');
    await book(tomorrow, 19 * 60 + 30, 2, null);

    // ---- Signing up and in, and the menu under your name

    const laila = await register('Laila Ibrahim', 'laila@nilespice.test', '1988-11-30', 'account');
    await page.locator('.account-menu summary, .account-menu button').first().click().catch(() => {});
    await frame('account');
    await page.keyboard.press('Escape');

    // ---- The menu and what guests say

    await go('/');
    await frame('menu');
    await go('/menu');
    await frame('menu');
    await page.locator('.menu-row').first().click().catch(() => {});
    await page.waitForTimeout(800);
    await frame('menu');
    await page.keyboard.press('Escape');
    await go(`/menu/${dishes[0]}/reviews`);
    await view('.review').catch(() => {});
    await frame('menu');

    // ---- A guest books a table, from the empty floor to the email

    await go('/book');
    await frame('booking');
    const lailaCode = await book(tomorrow, 20 * 60 + 30, 6, 'Family dinner. One of us uses a wheelchair.', 'booking');
    await dismissNotice();
    await go('/account/bookings');
    await frame('booking');
    await showEmail(lailaCode, 'booking');

    // ---- The same in Arabic, on a phone

    await page.setViewportSize(phone);
    await signOut();
    await language('ar');
    await go('/account/sign-in');
    await frame('arabic-phone');
    await go('/');
    await frame('arabic-phone');
    await register('منى سعيد', 'mona@nilespice.test', '1994-07-19');
    await language('ar');
    await rate(`/menu/${dishes[0]}/reviews`, 5, 'الطعم يجنن والكمية كبيرة.');
    await rate(`/menu/${dishes[2]}/reviews`, 5, 'متبّلة مظبوط، هطلبها تاني أكيد.');
    await rate('/reviews', 5, 'المكان حلو والخدمة سريعة.');
    const monaCode = await book(tomorrow, 20 * 60, 3, 'عيد ميلاد بنتي، لو ينفع ترابيزة جنب الشباك.', 'arabic-phone');
    await showEmail(monaCode, 'arabic-phone');
    await page.setViewportSize(desktop);
    await language('en');

    // ---- A host's day: signing in, today's list, and a guest arriving

    await signIn(staff.host, 'host-arrival');
    await go(`/bookings?day=${today}`);
    await frame('host-arrival');
    await go(`/bookings/${arriving}`);
    await frame('host-arrival');
    await submit('main', 'Mark arrived');
    await frame('host-arrival');

    // ---- A host cancels for the restaurant, and the guest is told why

    await go(`/bookings?day=${tomorrow}`);
    await frame('host-cancel');
    await go(`/bookings/${cancelled}`);
    await frame('host-cancel');
    await page.locator('main button:has-text("Cancel booking")').first().click();
    await page.waitForTimeout(500);
    await frame('host-cancel');
    await Promise.all([page.waitForLoadState('networkidle'), page.locator('dialog button:has-text("We\'re cancelling it")').click()]);
    await page.waitForLoadState('networkidle');
    await frame('host-cancel');
    await showEmail(cancelled, 'host-cancel', 'We had to cancel');

    // ---- The chef keeps the menu

    await signIn(staff.chef, 'chef');
    await go('/menu');
    await frame('chef');
    await go(`/menu/${dishes[0]}/edit`);
    await frame('chef');

    // ---- The owner: the dashboard, the people and the history

    await signIn(owner);
    await go('/dashboard');
    await frame('owner-dashboard');
    await go('/dashboard/users');
    await frame('owner-dashboard');
    await go('/dashboard/activity');
    await frame('owner-dashboard');

    // ---- The owner edits the site without code

    await go('/site');
    await frame('owner-editing');
    await go('/site/words');
    await frame('owner-editing');
    await go('/site/booking-emails/booked');
    await frame('owner-editing');
    await go('/site/tables');
    await frame('owner-editing');

    // ---- The owner recolors the site and sees it at once

    await go('/');
    await frame('recolor');
    await go('/site/look');
    const colorsTitle = page.locator('h2:has-text("Colors"), h3:has-text("Colors"), legend:has-text("Colors")').first();
    await colorsTitle.evaluate(e => e.scrollIntoView({ block: 'start' }));
    await frame('recolor');
    const colors = { Main: '#1e3a6e', Accent: '#e9b23c', Second: '#a33a1f', Soft: '#f2f4f8', Ink: '#13203a' };
    const before = {};
    for (const [name, value] of Object.entries(colors)) {
        const field = page.locator(`input[name="${name}"]`).first();
        before[name] = await field.inputValue();
        await field.fill(value);
    }
    await frame('recolor');
    await submit('form:has(input[name="Main"])', 'Save');
    await go('/');
    await frame('recolor');
    await go('/site/look');
    for (const [name, value] of Object.entries(before)) await page.locator(`input[name="${name}"]`).first().fill(value);
    await submit('form:has(input[name="Main"])', 'Save');

    for (const [gif, count] of Object.entries(frames)) log.push(`${gif}: ${count} steps`);
    return log;
}
