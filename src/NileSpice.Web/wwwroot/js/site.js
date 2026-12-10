(function () {
    'use strict';

    const $ = (selector, root = document) => root.querySelector(selector);
    document.documentElement.classList.add('js');

    // Words and number style for the page's language
    const ui = JSON.parse($('#ui-text').textContent);
    const locale = ui.language === 'ar' ? 'ar-EG-u-nu-arab' : 'en-US';
    const fill = (template, ...values) => values.reduce((text, value, i) => text.split('{' + i + '}').join(value), template);
    const number = new Intl.NumberFormat(locale);
    const plural = new Intl.PluralRules(ui.language);

    // Once the page scrolls under the top bar, the bar gets an edge
    const header = $('.site-header');
    const markScrolled = () => header.toggleAttribute('data-scrolled', window.scrollY > 4);
    window.addEventListener('scroll', markScrolled, { passive: true });
    markScrolled();

    // Phone menu
    const toggle = $('.nav-toggle');
    const nav = $('#site-nav');
    const account = $('.account-menu');
    function setNav(open) {
        toggle.setAttribute('aria-expanded', String(open));
        nav.toggleAttribute('data-open', open);
        if (!open && account) account.open = false;
    }
    toggle.addEventListener('click', () => setNav(toggle.getAttribute('aria-expanded') !== 'true'));
    nav.addEventListener('click', e => { if (e.target.closest('a')) setNav(false); });

    // The account menu closes on a click anywhere else, and Escape closes the innermost thing open
    document.addEventListener('click', e => { if (account && account.open && !account.contains(e.target)) account.open = false; });
    document.addEventListener('keydown', e => {
        if (e.key !== 'Escape') return;
        if (account && account.open) { account.open = false; $('summary', account).focus(); }
        else if (nav.hasAttribute('data-open')) { setNav(false); toggle.focus(); }
    });

    // Remove photos that fail to load, so the placeholder behind them shows
    document.addEventListener('error', e => {
        if (e.target.matches && e.target.matches('img[data-photo]')) e.target.remove();
    }, true);
    document.querySelectorAll('img[data-photo]').forEach(img => {
        if (img.complete && img.naturalWidth === 0 && img.loading !== 'lazy') img.remove();
    });

    // "Saved" style messages
    const notice = $('.notice');
    if (notice) {
        const close = () => notice.remove();
        $('.notice__close', notice).addEventListener('click', close);
        if (!notice.matches('.notice--problem')) setTimeout(close, 6000);
    }

    // Ask before something that can't be undone
    const dialog = $('#confirm');
    const accept = $('[data-accept]', dialog);
    const close = $('[data-close]', dialog);
    const usual = accept.textContent;
    const usualClose = close.textContent;
    let pending = null;
    const ask = form => {
        $('#confirm-title').textContent = form.dataset.confirm;
        $('#confirm-text').textContent = form.dataset.confirmText;
        accept.textContent = form.dataset.confirmButton || usual;
        close.textContent = form.dataset.confirmClose || usualClose;
        dialog.showModal();
    };
    document.addEventListener('submit', e => {
        const form = e.target;
        if (!form.dataset.confirm || form.dataset.choices || !dialog.showModal) return;
        e.preventDefault();
        pending = form;
        ask(form);
    });
    close.addEventListener('click', () => dialog.close());
    accept.addEventListener('click', () => { if (pending) pending.submit(); });
    dialog.addEventListener('close', () => {
        dialog.querySelectorAll('[data-choice]').forEach(choice => choice.remove());
        accept.hidden = false;
        pending = null;
    });

    // A form with several real buttons, such as who wanted a booking cancelled, shows one button that asks which in the box.
    // Forms always carry the attribute, so only one with a value is folded.
    if (dialog.showModal) document.querySelectorAll('form[data-choices]:not([data-choices=""])').forEach(form => {
        const buttons = [...form.querySelectorAll('button[type=submit]')];
        const opener = document.createElement('button');
        opener.type = 'button';
        opener.className = buttons[0].className;
        opener.textContent = form.dataset.choices;
        const which = $('.sr-only', buttons[0]);
        if (which) opener.append(which.cloneNode(true));
        buttons.forEach(button => button.hidden = true);
        form.append(opener);
        opener.addEventListener('click', () => {
            accept.hidden = true;
            for (const button of buttons) {
                const choice = document.createElement('button');
                choice.type = 'button';
                choice.className = 'btn btn--danger';
                choice.dataset.choice = '';
                choice.textContent = button.firstChild.textContent;
                choice.addEventListener('click', () => form.requestSubmit(button));
                accept.before(choice);
            }
            ask(form);
        });
    });

    // Opening hours, always in Cairo time. Minutes past midnight; 26:00 means 2 AM the next day.
    const DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
    const DAY = 24 * 60;
    const timeFormat = new Intl.DateTimeFormat(locale, { timeZone: 'UTC', hour: 'numeric', minute: '2-digit' });
    const clock = minutes => timeFormat.format(new Date(minutes * 60000)).replace(/\u202f/g, ' ');
    function openStatus(week, day, minutes) {
        const yesterday = (day + 6) % 7;
        const lateClose = week[yesterday].open ? week[yesterday].closes - DAY : 0;
        if (minutes < lateClose) return { open: true, today: yesterday, text: fill(ui.openNow, clock(lateClose)) };
        const { open, opens, closes } = week[day];
        if (open && minutes < opens) return { open: false, today: day, text: fill(ui.opensToday, clock(opens)) };
        if (open && minutes < closes) return { open: true, today: day, text: fill(ui.openNow, clock(closes)) };
        for (let ahead = 1; ahead <= 7; ahead++) {
            const next = week[(day + ahead) % 7];
            if (!next.open) continue;
            const text = ahead === 1 ? fill(ui.opensTomorrow, clock(next.opens)) : fill(ui.opensOn, next.name, clock(next.opens));
            return { open: false, today: day, text };
        }
        return null;
    }
    const statusLine = $('[data-hours]');
    if (statusLine) {
        const week = JSON.parse(statusLine.dataset.hours);
        const parts = Object.fromEntries(new Intl.DateTimeFormat('en-US', {
            timeZone: 'Africa/Cairo', weekday: 'long', hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
        }).formatToParts(new Date()).map(p => [p.type, p.value]));
        const status = openStatus(week, DAYS.indexOf(parts.weekday), Number(parts.hour) * 60 + Number(parts.minute));
        const today = status && $('.hours [data-day="' + status.today + '"]');
        if (status) {
            statusLine.textContent = status.text;
            statusLine.dataset.open = status.open;
            statusLine.hidden = false;
        }
        if (today) today.setAttribute('data-today', '');
    }

    // Arabic has several ways to write the same letter. Search treats them as one.
    const plain = text => text.toLowerCase()
        .replace(/[\u064B-\u0652\u0670\u0640]/g, '')
        .replace(/[أإآٱ]/g, 'ا').replace(/ة/g, 'ه').replace(/ى/g, 'ي');

    // Menu search and sorting
    const menu = $('[data-menu]');
    if (menu) {
        const courses = [...menu.querySelectorAll('[data-course]')].map(section => ({
            section,
            link: $('[data-course-link="' + section.id + '"]'),
            list: $('.menu-list', section),
            rows: [...section.querySelectorAll('.menu-row')]
        }));
        const rows = courses.flatMap(course => course.rows);
        const search = $('#search');
        const sort = $('#sort');
        const text = new Map(rows.map(row => [row, plain(row.dataset.text)]));
        const price = row => Number(row.dataset.price);
        const rating = row => Number($('[data-rating]', row).dataset.rating);
        const order = {
            rate: (a, b) => rating(b) - rating(a),
            low: (a, b) => price(a) - price(b),
            high: (a, b) => price(b) - price(a)
        };
        const update = () => {
            const words = plain(search.value).split(/\s+/).filter(Boolean);
            let shown = 0;
            rows.forEach(row => {
                row.hidden = !words.every(word => text.get(row).includes(word));
                if (!row.hidden) shown++;
            });
            courses.forEach(course => {
                course.list.append(...(order[sort.value] ? [...course.rows].sort(order[sort.value]) : course.rows));
                course.section.hidden = course.link.hidden = course.rows.every(row => row.hidden);
            });
            $('[data-count]').textContent = fill(ui.dishes[plural.select(shown)], number.format(shown));
            $('[data-no-match]').hidden = shown > 0;
        };
        // Pressing a dish opens it as a card with a big photo. The card holds a copy of what the row shows.
        const card = $('[data-dish-card]', menu);
        const cardBody = $('[data-card-body]', card);
        const cardReviews = $('[data-card-reviews]', card);
        let opened = null;
        // What someone typed stays until it's saved, even when the card closes or the reviews load again.
        const drafts = new Map();
        // What people said comes a moment later, because most people never open most cards.
        const loadReviews = async () => {
            const row = opened;
            try {
                const answer = await fetch(row.dataset.reviews, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, cache: 'no-store' });
                if (!answer.ok || opened !== row) return;
                const words = await answer.text();
                if (opened !== row) return;
                cardReviews.innerHTML = words;
                cardReviews.hidden = false;
                const form = $('[data-rate-form]', cardReviews);
                const draft = drafts.get(row);
                if (!form || !draft) return;
                form.elements.stars.value = draft.get('stars');
                form.elements.comment.value = draft.get('comment');
                showForm();
            } catch {
                // The card is useful without them.
            }
        };
        const showForm = () => {
            const edit = $('details', cardReviews);
            if (edit) edit.open = true;
        };
        const goTo = place => {
            const form = $('[data-rate-form]', cardReviews);
            if (place !== 'mine' || !form) return cardReviews.scrollIntoView({ block: 'nearest' });
            showForm();
            ($(':checked', form) || form.elements.stars[0]).focus({ preventScroll: true });
            form.scrollIntoView({ block: 'nearest' });
        };
        const openCard = async (row, place) => {
            opened = row;
            cardBody.replaceChildren(...[...row.children].map(part => part.cloneNode(true)));
            const title = $('h3', cardBody);
            title.textContent = title.textContent;
            title.id = 'dish-card-title';
            title.tabIndex = -1;
            title.autofocus = true;
            const photo = $('img', cardBody);
            if (photo) photo.loading = 'eager';
            card.showModal();
            card.firstElementChild.scrollTop = 0;
            await loadReviews();
            if (opened === row && place) goTo(place);
        };
        rows.forEach(row => {
            const title = $('h3', row);
            const open = document.createElement('button');
            open.type = 'button';
            open.className = 'menu-row__open';
            open.setAttribute('aria-haspopup', 'dialog');
            open.append(...title.childNodes);
            title.append(open);
        });
        menu.addEventListener('click', e => {
            const link = e.target.closest('[data-open-reviews]');
            const row = e.target.closest('.menu-row') || (link && opened);
            if (!row || (link && (e.ctrlKey || e.metaKey || e.shiftKey))) return;
            if (link) {
                e.preventDefault();
                const place = link.dataset.openReviews || 'reviews';
                if (card.open) goTo(place);
                else openCard(row, place);
                return;
            }
            const control = e.target.closest('a, button, form');
            if (control ? !control.matches('.menu-row__open') : !getSelection().isCollapsed) return;
            openCard(row);
        });
        $('[data-card-close]', card).addEventListener('click', () => card.close());
        card.addEventListener('click', e => { if (e.target === card) card.close(); });
        card.addEventListener('close', () => {
            opened = null;
            cardBody.replaceChildren();
            cardReviews.replaceChildren();
            cardReviews.hidden = true;
        });

        search.addEventListener('input', update);
        sort.addEventListener('change', update);
        $('[data-filters]').hidden = false;
        update();

        cardReviews.addEventListener('input', () => drafts.set(opened, new FormData($('[data-rate-form]', cardReviews))));

        // Saving changes only this dish, so the search and the place on the page stay as they were
        menu.addEventListener('submit', async e => {
            const form = e.target;
            if (!form.matches('[data-rate-form]')) return;
            e.preventDefault();
            if (form.hasAttribute('aria-busy')) return;
            const row = opened;
            const problem = $('[data-rate-problem]', form);
            let message = ui.notSaved;
            form.setAttribute('aria-busy', 'true');
            problem.textContent = '';
            try {
                const answer = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'XMLHttpRequest' } });
                const words = await answer.text();
                if (answer.status === 400 && (answer.headers.get('Content-Type') || '').startsWith('text/plain')) message = words;
                if (!answer.ok) throw new Error(message);
                const holder = document.createElement('template');
                holder.innerHTML = words;
                const fresh = holder.content.firstElementChild;
                drafts.delete(row);
                $('[data-rating]', row).replaceWith(fresh.cloneNode(true));
                if (opened !== row) return;
                $('[data-rating]', cardBody).replaceWith(fresh);
                await loadReviews();
                const edit = opened === row && $('summary', cardReviews);
                if (!edit) return;
                $('[data-rate-saved]', cardReviews).textContent = ui.saved;
                edit.focus();
            } catch {
                problem.textContent = message;
            } finally {
                form.removeAttribute('aria-busy');
            }
        });
    }

    // Coming to a page to change your rating opens the form
    const myRating = location.hash === '#my-rating' && $('details#my-rating');
    if (myRating) myRating.open = true;

    // The colors and letters page shows itself the way you choose
    const darker = { '--karkadeh': '--karkadeh-deep', '--nile': '--nile-deep' };
    document.querySelectorAll('[data-live-style]').forEach(input => input.addEventListener('input', () => {
        const name = input.dataset.liveStyle;
        const style = document.documentElement.style;
        style.setProperty(name, input.value);
        if (darker[name]) style.setProperty(darker[name], 'color-mix(in srgb, ' + input.value + ' 76%, black)');
    }));

    // Letters: the page shows the ones for its own language, and Arabic on an English page takes the Arabic pages' letters
    const fontPicks = [...document.querySelectorAll('[data-live-font]')];
    const fallback = { '--display': 'Georgia, serif', '--body': '"Segoe UI", sans-serif' };
    fontPicks.forEach(pick => pick.addEventListener('input', () => {
        const variable = pick.dataset.liveFont;
        const both = fontPicks.filter(p => p.dataset.liveFont === variable);
        const arabic = both.find(p => !p.hasAttribute('data-english'));
        const english = both.find(p => p.hasAttribute('data-english'));
        const shown = ui.language === 'en' && english && english.value ? english : arabic;
        const families = [...new Set([shown.value, arabic.value])].map(font => '"' + font + '"');
        const style = document.documentElement.style;
        style.setProperty(variable, families.concat(fallback[variable]).join(', '));
        const weight = shown.selectedOptions[0].dataset.weight;
        if (weight) style.setProperty('--display-weight', weight);
    }));

    // Photo from the device, or from a link, with a preview
    const photoField = $('[data-photo-field]');
    if (photoField) {
        const source = $('[data-preview-source]', photoField);
        const file = $('input[type="file"]', photoField);
        const fileName = $('[data-photo-name]', photoField);
        const problem = $('[data-valmsg-for="PhotoFile"]', photoField);
        const remove = $('[data-photo-remove]', photoField);
        const needed = photoField.dataset.photoField === 'needed';
        const words = $('[data-photo-text]', photoField);
        const face = $('.plate__face', photoField);
        const hint = fileName.textContent;
        let timer;
        let chosen = '';
        const show = () => {
            face.replaceChildren();
            const link = chosen || !source ? chosen : source.value.trim();
            // Where a photo is needed, only the one just chosen can be taken back
            remove.hidden = needed ? !chosen : !link;
            if (words) words.textContent = link ? words.dataset.change : words.dataset.add;
            if (!link) return;
            const img = new Image();
            img.alt = '';
            img.dataset.photo = '';
            img.src = link;
            face.append(img);
        };
        file.addEventListener('change', () => {
            URL.revokeObjectURL(chosen);
            const tooBig = file.files.length > 0 && file.files[0].size > Number(file.dataset.max);
            if (tooBig) file.value = '';
            problem.textContent = tooBig ? file.dataset.tooBig : '';
            chosen = file.files.length ? URL.createObjectURL(file.files[0]) : '';
            fileName.textContent = chosen ? file.files[0].name : hint;
            show();
        });
        if (source) source.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(show, 300); });
        remove.addEventListener('click', () => {
            URL.revokeObjectURL(chosen);
            chosen = file.value = problem.textContent = '';
            fileName.textContent = hint;
            if (source && !needed) source.value = '';
            show();
            file.focus();
        });
        show();
    }

    // Your own photo: choosing one shows it and saves it
    const ownPhoto = $('[data-own-photo]');
    if (ownPhoto) {
        const file = $('input[type="file"]', ownPhoto);
        const text = $('[data-busy]', ownPhoto);
        const problem = $('#photo-problem');
        const idle = text.textContent;
        file.addEventListener('change', () => {
            if (!file.files.length) return;
            const tooBig = file.files[0].size > Number(file.dataset.max);
            problem.textContent = tooBig ? file.dataset.tooBig : '';
            if (tooBig) { ownPhoto.reset(); return; }
            const img = new Image();
            img.alt = '';
            img.src = URL.createObjectURL(file.files[0]);
            img.addEventListener('error', () => img.remove());
            $('.avatar', ownPhoto).append(img);
            text.textContent = text.dataset.busy;
            ownPhoto.requestSubmit();
        });
        // The Back button can bring this page back half way through saving
        window.addEventListener('pageshow', e => {
            if (!e.persisted) return;
            ownPhoto.reset();
            text.textContent = idle;
        });
    }

    // Tables and rooms: drag one, or move the one in focus with the arrow keys. Each move is saved at once.
    const editor = $('[data-floor-editor]');
    if (editor) {
        const map = $('svg', editor);
        const [left, top, right, bottom] = JSON.parse(map.dataset.inside);
        const token = $('input[name="__RequestVerificationToken"]', editor).value;
        const SNAP = 10;
        const keep = (spot, x, y) => {
            const w = Number(spot.dataset.halfWidth), h = Number(spot.dataset.halfHeight);
            return [Math.min(Math.max(x, left + w), right - w), Math.min(Math.max(y, top + h), bottom - h)];
        };
        const put = (spot, [x, y]) => {
            spot.dataset.x = x;
            spot.dataset.y = y;
            spot.setAttribute('transform', `translate(${x} ${y})`);
        };
        const save = async spot => {
            const body = new FormData();
            body.append('X', spot.dataset.x);
            body.append('Y', spot.dataset.y);
            body.append('__RequestVerificationToken', token);
            try {
                const answer = await fetch(spot.dataset.move, { method: 'POST', body, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
                if (!answer.ok) throw new Error(answer.status);
                const kept = await answer.json();
                put(spot, [kept.x, kept.y]);
            } catch {
                location.reload();
            }
        };
        const point = e => new DOMPoint(e.clientX, e.clientY).matrixTransform(map.getScreenCTM().inverse());

        // On a narrow screen the floor scrolls sideways, so bring the chosen place into view
        const chosen = $('.spot--chosen', map);
        if (chosen) {
            const scroller = map.parentElement;
            const place = chosen.getBoundingClientRect(), view = scroller.getBoundingClientRect();
            scroller.scrollLeft += place.left + place.width / 2 - (view.left + view.width / 2);
        }

        let drag = null;
        map.addEventListener('pointerdown', e => {
            const spot = e.target.closest('[data-move]');
            if (!spot || e.button !== 0) return;
            const at = point(e);
            delete spot.dataset.dragged;
            drag = { spot, from: at, dx: at.x - spot.dataset.x, dy: at.y - spot.dataset.y, moved: false };
            spot.setPointerCapture(e.pointerId);
        });
        map.addEventListener('pointermove', e => {
            if (!drag) return;
            const at = point(e);
            if (!drag.moved && Math.hypot(at.x - drag.from.x, at.y - drag.from.y) < 6) return;
            drag.moved = true;
            drag.spot.classList.add('spot--moving');
            const snap = n => Math.round(n / SNAP) * SNAP;
            put(drag.spot, keep(drag.spot, snap(at.x - drag.dx), snap(at.y - drag.dy)));
        });
        const drop = () => {
            if (!drag) return;
            const { spot, moved } = drag;
            drag = null;
            spot.classList.remove('spot--moving');
            if (!moved) return;
            spot.dataset.dragged = 'yes';
            save(spot);
        };
        // The click that ends a drag doesn't open the place
        map.addEventListener('click', e => {
            const spot = e.target.closest('[data-dragged]');
            if (!spot) return;
            e.preventDefault();
            delete spot.dataset.dragged;
        });
        map.addEventListener('pointerup', drop);
        map.addEventListener('pointercancel', drop);

        const waiting = new Map();
        map.addEventListener('keydown', e => {
            const spot = e.target.closest('[data-move]');
            const way = { ArrowUp: [0, -1], ArrowDown: [0, 1], ArrowLeft: [-1, 0], ArrowRight: [1, 0] }[e.key];
            if (!spot || !way) return;
            e.preventDefault();
            const by = e.shiftKey ? 5 * SNAP : SNAP;
            put(spot, keep(spot, Number(spot.dataset.x) + way[0] * by, Number(spot.dataset.y) + way[1] * by));
            clearTimeout(waiting.get(spot));
            waiting.set(spot, setTimeout(() => save(spot), 500));
        });
    }

    // The booking page. Every choice is a link, so it works without this. Here only the part that changed is swapped in,
    // so the page doesn't jump to the top and a note being typed stays.
    const booking = $('[data-booking]');
    if (booking) {
        let loading = null;
        const swap = async (url, remember, key) => {
            // Enter in the guests box can send the same thing twice.
            if (url === loading) return;
            loading = url;
            const note = $('textarea[name="Note"]', booking)?.value;
            booking.setAttribute('aria-busy', 'true');
            try {
                const response = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
                if (!response.ok) throw new Error(response.statusText);
                booking.innerHTML = await response.text();
            } catch {
                location.href = url;
                return;
            } finally {
                loading = null;
                booking.removeAttribute('aria-busy');
            }

            const textarea = $('textarea[name="Note"]', booking);
            if (textarea && note) textarea.value = note;
            if (remember) history.pushState(null, '', url);

            // Keep the keyboard where it was, or on the ticket when that link is gone.
            if (key) (booking.querySelector(`[data-key="${CSS.escape(key)}"]`) ?? $('#ticket', booking))?.focus({ preventScroll: true });
        };

        booking.addEventListener('click', event => {
            const link = event.target.closest('a[data-swap]');
            if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            // Links on the floor plan are SVG links, whose href isn't a plain string.
            swap(link.getAttribute('href'), true, link.dataset.key);
        });
        // How many you are can be typed. It goes on Enter, or when you leave the box with a new number.
        booking.addEventListener('submit', event => {
            const form = event.target.closest('form[data-swap]');
            if (!form) return;
            event.preventDefault();
            const url = new URL(form.action);
            url.search = new URLSearchParams(new FormData(form));
            swap(url.pathname + url.search + url.hash, true, 'guests');
        });
        booking.addEventListener('change', event => event.target.closest('form[data-swap]')?.requestSubmit());
        addEventListener('popstate', () => swap(location.href, false));
    }

    // The eye in password fields
    document.querySelectorAll('.password__show').forEach(button => {
        const input = $('input', button.parentElement);
        const show = on => {
            input.type = on ? 'text' : 'password';
            button.setAttribute('aria-pressed', String(on));
        };
        button.hidden = false;
        button.addEventListener('click', () => show(input.type === 'password'));
        // Hidden again before sending, so browsers don't remember it as ordinary text
        input.form.addEventListener('submit', () => show(false));
    });
})();
