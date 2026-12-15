'use strict';
(() => {
    const $ = (s, root = document) => root.querySelector(s);
    const $$ = (s, root = document) => [...root.querySelectorAll(s)];
    document.documentElement.classList.remove('no-js');
    const body = document.body;
    const toggle = $('.mobile-toggle');
    const sidebar = $('#sidebar');
    const smallScreen = matchMedia('(max-width: 900px)');
    function syncNav() {
        if (sidebar)
            sidebar.inert = smallScreen.matches && !body.classList.contains('nav-open');
    }
    smallScreen.addEventListener('change', () => {
        body.classList.remove('nav-open');
        toggle?.setAttribute('aria-expanded', 'false');
        syncNav();
    });
    syncNav();
    function nav(open) {
        body.classList.toggle('nav-open', open);
        toggle?.setAttribute('aria-expanded', String(open));
        syncNav();
        if (open)
            $('a', sidebar)?.focus();
        else
            toggle?.focus();
    }
    toggle?.addEventListener('click', () => nav(!body.classList.contains('nav-open')));
    $('[data-close-nav]')?.addEventListener('click', () => nav(false));
    document.addEventListener('keydown', e => {
        if (e.key === 'Escape') {
            if (body.classList.contains('nav-open'))
                nav(false);
            $$('.account-menu[open]').forEach(el => el.open = false);
        }
    });
    document.addEventListener('click', e => {
        $$('.account-menu[open]').forEach(el => {
            if (!el.contains(e.target))
                el.open = false;
        });
        if (e.target.closest('.notice-close'))
            e.target.closest('.notice')?.remove();
    });
    // Role selection changes the label only; server-side role checks are authoritative.
    const login = $('#login-form');
    if (login) {
        const role = () => {
            const r = $('input[name="Role"]:checked', login)?.value || 'Employee';
            $('#id-label').textContent = `${r} ID`;
            $('#PersonnelId').placeholder = `Enter your ${r.toLowerCase()} ID`;
        };
        login.addEventListener('change', role);
        role();
    }
    $$('[data-password-toggle]').forEach(button => button.addEventListener('click', () => {
        const input = document.getElementById(button.dataset.passwordToggle);
        if (!input)
            return;
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
        $('i', button).className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
    }));
    $$('[data-counter]').forEach(counter => {
        const field = document.getElementById(counter.dataset.counter);
        if (!field)
            return;
        const update = () => counter.textContent = `${field.value.length} / ${field.maxLength}`;
        field.addEventListener('input', update);
        update();
    });
    const editor = $('#request-form');
    if (editor) {
        const input = name => $(`[name="${name}"]`, editor);
        const val = name => input(name)?.value || '';
        const set = (id, text) => {
            const target = document.getElementById(id);
            if (target)
                target.textContent = text;
        };
        const update = () => {
            if (editor.dataset.kind === 'Leave') {
                const start = val('StartDate'), end = val('EndDate');
                const s = Date.parse(start + 'T00:00:00Z'), t = Date.parse(end + 'T00:00:00Z');
                let days = 0;
                const valid = start && end && Number.isFinite(s) && Number.isFinite(t) && s <= t && start.slice(0, 4) === end.slice(0, 4);
                if (valid)
                    for (let i = s; i <= t; i += 86400000) {
                        const dow = new Date(i).getUTCDay();
                        if (dow !== 0 && dow !== 6)
                            days++;
                    }
                set('duration-preview', valid ? `${days} day(s)` : '—');
                input('EndDate').setCustomValidity(start && end && !valid ? 'Choose inclusive dates in the same calendar year.' : valid && days === 0 ? 'Choose at least one weekday.' : '');
                const select = input('LeaveTypeId');
                const limited = select.selectedOptions[0]?.dataset.limited;
                const balance = $$('#balance-data span').find(x => x.dataset.type === select.value && x.dataset.year === start.slice(0, 4));
                set('balance-preview', limited === 'false' ? 'Not balance-limited' : balance ? `${balance.dataset.remaining} days` : 'No annual entitlement selected');
                set('projected-preview', balance && valid ? `${Number(balance.dataset.remaining) - days} days` : '—');
            }
            else {
                const minutes = v => /^\d\d:\d\d$/.test(v) ? Number(v.slice(0, 2)) * 60 + Number(v.slice(3, 5)) : NaN;
                const n = minutes(val('EndTime')) - minutes(val('StartTime'));
                set('duration-preview', n > 0 ? `${Math.floor(n / 60)}h ${n % 60}m` : '—');
                input('EndTime').setCustomValidity(val('StartTime') && val('EndTime') && !(n > 0) ? 'End time must be later on the same day.' : '');
            }
        };
        editor.addEventListener('input', update);
        editor.addEventListener('change', update);
        update();
    }
    const adjust = $('#AdjustmentDays');
    if (adjust && $('#CurrentRemaining')) {
        const entitlement = $('#EntitlementDays');
        const currentEntitlement = $('#CurrentEntitlement');
        const update = () => {
            const delta = entitlement && currentEntitlement
                ? Number(entitlement.value) - Number(currentEntitlement.value) : 0;
            const n = Number($('#CurrentRemaining').value) + delta + Number(adjust.value);
            $('#ProjectedRemaining').value = Number.isFinite(n) ? n.toFixed(2) : '';
            adjust.setCustomValidity(n < -0.000001 || n > 9999.990001 ? 'Projected balance must stay within 0–9999.99.' : '');
        };
        adjust.addEventListener('input', update);
        entitlement?.addEventListener('input', update);
        update();
    }
    const dirty = new Set();
    $$('form[data-dirty]').forEach(form => form.addEventListener('input', () => dirty.add(form)));
    window.addEventListener('beforeunload', e => {
        if (dirty.size) {
            e.preventDefault();
            e.returnValue = '';
        }
    });
    const dialog = $('#confirm-dialog');
    let awaiting = null, submitter = null;
    document.addEventListener('submit', event => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || form.id === 'ai-form' || form.dataset.ajax === 'true')
            return;
        if (form.dataset.confirm && form.dataset.confirmed !== 'yes') {
            if (dialog?.showModal) {
                event.preventDefault();
                awaiting = form;
                submitter = event.submitter;
                $('#confirm-message').textContent = form.dataset.confirm;
                dialog.showModal();
                $('#confirm-no').focus();
                return;
            }
            if (!window.confirm(form.dataset.confirm)) {
                event.preventDefault();
                return;
            }
        }
        dirty.delete(form);
        if (form.dataset.submitting === 'yes') {
            event.preventDefault();
            return;
        }
        form.dataset.submitting = 'yes';
        // Do not disable form controls before the browser serializes fields.
        setTimeout(() => $$('button[type="submit"]', form).forEach(b => {
            b.disabled = true;
            b.setAttribute('aria-busy', 'true');
        }), 0);
    });
    $('#confirm-no')?.addEventListener('click', () => dialog.close());
    $('#confirm-yes')?.addEventListener('click', () => {
        const f = awaiting, s = submitter;
        if (!f)
            return;
        f.dataset.confirmed = 'yes';
        dialog.close();
        f.requestSubmit(s || undefined);
        delete f.dataset.confirmed;
    });
    dialog?.addEventListener('close', () => {
        awaiting = null;
        submitter = null;
    });
    window.addEventListener('pageshow', e => {
        if (e.persisted)
            $$('form[data-submitting]').forEach(f => {
                delete f.dataset.submitting;
                $$('button[type="submit"]', f).forEach(b => {
                    b.disabled = false;
                    b.removeAttribute('aria-busy');
                });
            });
    });
    // AJAX manager filtering and pagination. Without JavaScript the same GET endpoint works normally.
    const filter = $('#filter-form[data-ajax="true"]');
    const region = $('#table-region');
    let activeRequest = null;
    if (filter && region) {
        async function load(url) {
            activeRequest?.abort();
            const controller = new AbortController();
            activeRequest = controller;
            const target = new URL(url, location.href);
            target.searchParams.delete('partial');
            const request = new URL(target);
            request.searchParams.set('partial', 'true');
            region.setAttribute('aria-busy', 'true');
            region.innerHTML = '<div class="surface loading-state" role="status">Loading requests…</div>';
            try {
                const response = await fetch(request, { signal: controller.signal, headers: { 'X-Requested-With': 'fetch' } });
                if (response.redirected) {
                    location.assign(response.url);
                    return;
                }
                if (!response.ok)
                    throw new Error('Request failed');
                const html = await response.text();
                if (controller.signal.aborted)
                    return;
                region.innerHTML = html;
                history.pushState(null, '', target);
                const kind = target.searchParams.get('kind') || '';
                const title = kind || (target.searchParams.get('history') === 'true' ? 'Request history' : 'Request queue');
                const heading = $('.page-head h1');
                if (heading)
                    heading.textContent = title;
                document.title = title + ' • Zentra';
            }
            catch (error) {
                if (controller.signal.aborted)
                    return;
                region.innerHTML = '<div class="surface empty-state"><h3>Unable to load requests</h3><p>Check your connection and try again.</p></div>';
                const retry = document.createElement('button');
                retry.type = 'button';
                retry.className = 'btn z-primary me-2';
                retry.textContent = 'Retry';
                retry.onclick = () => load(target);
                $('.empty-state', region).append(retry);
                const full = document.createElement('a');
                full.href = target;
                full.className = 'btn z-secondary';
                full.textContent = 'Reload full page';
                $('.empty-state', region).append(full);
            }
            finally {
                if (activeRequest === controller)
                    region.removeAttribute('aria-busy');
            }
        }
        filter.addEventListener('submit', e => {
            e.preventDefault();
            const url = new URL(filter.action);
            url.search = new URLSearchParams(new FormData(filter)).toString();
            load(url);
        });
        region.addEventListener('click', e => {
            const a = e.target.closest('.pagination-links a');
            if (a) {
                e.preventDefault();
                load(a.href);
            }
        });
        window.addEventListener('popstate', () => location.reload());
    }
    const ai = $('#ai-form');
    ai?.addEventListener('submit', async (e) => {
        e.preventDefault();
        const button = $('button[type="submit"]', ai);
        const out = $('#ai-result');
        if (!out)
            return;
        if (button) {
            button.disabled = true;
            button.setAttribute('aria-busy', 'true');
        }
        out.hidden = false;
        out.className = 'ai-feedback is-loading preserve';
        out.textContent = 'Generating aggregate summary…';
        try {
            const response = await fetch(ai.action, {
                method: 'POST',
                body: new FormData(ai),
                headers: { 'X-Requested-With': 'fetch', 'Accept': 'application/json' }
            });
            if (response.redirected) {
                location.assign(response.url);
                return;
            }
            if (!response.ok)
                throw new Error();
            const data = await response.json();
            if (data.ok && data.message) {
                out.className = 'ai-feedback is-success preserve';
                out.textContent = 'AI-generated summary.\n\n' + data.message;
            }
            else {
                out.className = 'ai-feedback is-error preserve';
                out.textContent = data.message || 'AI service unavailable. Reports remain available.';
            }
        }
        catch {
            out.className = 'ai-feedback is-error preserve';
            out.textContent = 'AI service unavailable. Reports remain available.';
        }
        finally {
            if (button) {
                button.disabled = false;
                button.removeAttribute('aria-busy');
            }
        }
    });
})();
