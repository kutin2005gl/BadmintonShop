// TV1: khoi tao tuong tac gio hang
(() => {
    const badge = document.getElementById('gio-so-luong');
    const cartButton = document.getElementById('btn-gio');
    const toast = document.getElementById('gio-toast');
    const drawer = document.getElementById('gio-drawer');
    const overlay = document.getElementById('gio-overlay');
    const drawerContent = document.getElementById('gio-noi-dung');
    const returnKey = 'cart.return';
    const restoreKey = 'cart.restore';
    const pointLifetime = 30 * 60 * 1000;
    let toastTimer;
    let drawerRequest;
    let pendingAdd = Promise.resolve();
    let drawerUpdatePending = false;
    let countSeq = 0;
    let shownSeq = 0;

    // TV1: doc diem quay lai tu phien trinh duyet
    function readPoint(key) {
        try {
            const point = JSON.parse(sessionStorage.getItem(key));
            if (!Number.isFinite(point?.ts)) return null;
            const age = Date.now() - point.ts;
            if (age < 0 || age > pointLifetime) return null;
            const url = new URL(point.url, location.origin);
            return url.origin === location.origin && Number.isFinite(point.scroll)
                ? { url: url.href, scroll: point.scroll, ts: point.ts }
                : null;
        } catch {
            return null;
        }
    }

    // TV1: luu hoac xoa diem quay lai
    function savePoint(key, point) {
        try {
            if (point) sessionStorage.setItem(key, JSON.stringify(point));
            else sessionStorage.removeItem(key);
        } catch {
            // Links keep their normal destination when session storage is unavailable.
        }
    }

    // TV1: hien thi thong bao gio hang
    function showToast(message, success) {
        clearTimeout(toastTimer);
        toast.textContent = message;
        toast.classList.toggle('cart-toast-error', !success);
        // Thanh cong: an khoi man hinh (anh bay + badge da du), van doc cho trinh doc man hinh.
        toast.classList.toggle('cart-toast-silent', success);
        toastTimer = setTimeout(
            // TV1: an thong bao sau thoi gian hien thi
            () => { toast.textContent = ''; }, 4500);
    }

    // TV1: cap nhat tong so luong tren bieu tuong gio
    function setCount(count) {
        badge.textContent = count;
        badge.hidden = count === 0;
        cartButton.setAttribute('aria-label', `Giỏ hàng (${count})`);
    }

    // TV1: chi hien so luong moi nhat (ket qua cu den sau khong ghi de)
    function applyCount(count, seq) {
        if (seq < shownSeq) return;
        shownSeq = seq;
        setCount(count);
    }

    // TV1: tai lai noi dung ngan gio; giuNoiDung=true thi giu noi dung cu den khi co ban moi (khong nhay trang)
    async function refreshDrawer(giuNoiDung = false, tieuDiem = null) {
        drawerRequest?.abort();
        const request = new AbortController();
        drawerRequest = request;
        if (!giuNoiDung || drawerContent.childElementCount === 0) drawerContent.textContent = 'Đang tải giỏ hàng…';
        drawerContent.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(drawerContent.dataset.url, { signal: request.signal });
            if (!response.ok) throw new Error();
            const html = await response.text();
            if (!request.signal.aborted) {
                const cuon = drawerContent.querySelector('.overflow-y-auto')?.scrollTop ?? 0;
                drawerContent.innerHTML = html;
                const danhSach = drawerContent.querySelector('.overflow-y-auto');
                if (danhSach) danhSach.scrollTop = cuon;
                traTieuDiem(tieuDiem);
            }
        } catch {
            if (!request.signal.aborted) drawerContent.textContent = 'Chưa tải được giỏ hàng. Hãy mở lại để thử lại.';
        } finally {
            if (drawerRequest === request) drawerContent.removeAttribute('aria-busy');
        }
    }

    // TV1: ghi nho nut vua bam trong ngan gio (form, ma SP, nhan) de tra tieu diem sau khi tai lai
    function nhoTieuDiem(form, button) {
        if (document.activeElement !== button) return null;
        return { action: form.action, maSP: form.elements.maSP?.value, nhan: button.getAttribute('aria-label') };
    }

    // TV1: tra tieu diem ve nut tuong ung sau khi tai lai; khong con thi ve nut dong ngan gio
    function traTieuDiem(tieuDiem) {
        if (!tieuDiem) return;
        const form = [...drawerContent.querySelectorAll('form')].find(
            // TV1: tim form cung hanh dong va cung san pham
            f => f.action === tieuDiem.action && f.elements.maSP?.value === tieuDiem.maSP);
        const nut = [...(form?.querySelectorAll('button[type="submit"]') ?? [])].find(
            // TV1: tim nut cung nhan (Giam/Tang/Xoa)
            b => b.getAttribute('aria-label') === tieuDiem.nhan);
        (nut && !nut.disabled ? nut : document.getElementById('gio-dong')).focus({ preventScroll: true });
    }

    // TV1: dong ngan gio va tra tieu diem ve nut gio
    function closeDrawer() {
        drawerRequest?.abort();
        drawer.inert = true;
        drawer.classList.add('translate-x-full');
        overlay.classList.add('hidden');
        cartButton.focus({ preventScroll: true });
    }

    if (drawer) {
        document.getElementById('gio-dong').addEventListener('click', closeDrawer);
        document.getElementById('gio-tiep-tuc').addEventListener('click', closeDrawer);
        overlay.addEventListener('click', closeDrawer);
        document.addEventListener('keydown',
            // TV1: dong ngan gio khi bam Escape
            event => {
                if (event.key === 'Escape' && !drawer.inert) closeDrawer();
            });
    }

    // TV1: xu ly lien ket mo gio va tiep tuc chon hang
    function clickCart(event) {
        const link = event.target.closest('[data-cart-link], [data-cart-return]');
        if (!link || event.defaultPrevented || event.button !== 0 ||
            event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;

        if (link.hasAttribute('data-cart-return')) {
            const point = readPoint(returnKey);
            if (!point) return;
            event.preventDefault();
            savePoint(restoreKey, point);
            savePoint(returnKey, null);
            location.assign(point.url);
            return;
        }

        // TV1: chi luu diem quay lai khi dang o trang mua hang (khong phai trang gio/dat hang)
        if (document.body.dataset.cartPage !== 'true' && !link.closest('#gio-drawer')) {
            savePoint(returnKey, { url: location.href, scroll: window.scrollY, ts: Date.now() });
        }
        if (link === cartButton && drawer) {
            event.preventDefault();
            drawer.inert = false;
            drawer.classList.remove('translate-x-full');
            overlay.classList.remove('hidden');
            document.getElementById('gio-dong').focus({ preventScroll: true });
            refreshDrawer();
        }
    }

    // TV1: gui form them hang va cap nhat ngan gio bang AJAX
    function submitCart(event) {
        const form = event.target;
        const inDrawer = Boolean(form.closest('#gio-drawer'));
        if ((!inDrawer && !form.matches('[data-cart-add]')) || !window.fetch || event.defaultPrevented) return;
        event.preventDefault();
        const button = form.querySelector('button[type="submit"]');
        if (button.disabled || (inDrawer && drawerUpdatePending)) return;
        const productImage = inDrawer ? null : form.closest('[data-cart-scope]')?.querySelector('[data-cart-image]');
        const body = new URLSearchParams(new FormData(form));
        const tieuDiem = inDrawer ? nhoTieuDiem(form, button) : null;
        if (inDrawer) {
            body.set('returnUrl', location.pathname + location.search);
            drawerUpdatePending = true;
        }
        button.disabled = true;
        pendingAdd = pendingAdd.then(
            // TV1: gui lan luot cac yeu cau ghi gio
            async () => {
                try {
                    const response = await fetch(form.action, {
                        method: 'POST',
                        headers: { 'X-Requested-With': 'XMLHttpRequest' },
                        body
                    });
                    const result = await response.json();
                    if (typeof result.thanhCong !== 'boolean' || !Number.isInteger(result.tongSoLuong)) throw new Error();
                    const seq = ++countSeq;
                    if (result.thanhCong && productImage && window.bayVaoGio) {
                        window.bayVaoGio.bay(productImage, cartButton).then(
                            // TV1: cap nhat so luong khi anh bay cham gio
                            () => applyCount(result.tongSoLuong, seq));
                    } else {
                        applyCount(result.tongSoLuong, seq);
                    }
                    showToast(result.thongBao, result.thanhCong);
                } catch {
                    showToast('Chưa xác nhận được kết quả. Hãy kiểm tra giỏ hàng rồi thử lại.', false);
                } finally {
                    if (drawer && !drawer.inert) await refreshDrawer(true, tieuDiem);
                    if (inDrawer) drawerUpdatePending = false;
                    button.disabled = false;
                }
            });
    }

    document.addEventListener('click', clickCart);
    document.addEventListener('submit', submitCart);

    if (document.querySelector('[data-cart-return]') &&
        (!document.referrer || new URL(document.referrer).origin !== location.origin)) {
        savePoint(returnKey, null);
    }

    const restore = readPoint(restoreKey);
    if (restore?.url === location.href) {
        savePoint(restoreKey, null);
        window.scrollTo(0, restore.scroll);
        if (window.scrollY < restore.scroll && document.readyState !== 'complete') {
            window.addEventListener('load',
                // TV1: khoi phuc vi tri cuon sau khi tai trang
                () => window.scrollTo(0, restore.scroll), { once: true });
        }
    }
})();
