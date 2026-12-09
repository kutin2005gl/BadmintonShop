// O dia chi o trang Dang ky / Ho so: chon tinh/thanh, phuong/xa tu danh sach (cung du lieu voi trang Dat hang)
(function () {
    document.querySelectorAll('[data-dia-chi]').forEach(function (khoi) {
        var oTinh = khoi.querySelector('select[name="TinhThanh"]');
        var oPhuong = khoi.querySelector('select[name="PhuongXa"]');
        var oChiTiet = khoi.querySelector('input[name="DiaChi"]');
        var goiY = khoi.querySelector('[data-goi-y]');
        var danhSach = [];

        // TV1: do cac lua chon vao mot o chon
        function doLuaChon(o, nhan, ten, chon) {
            o.replaceChildren(new Option(nhan, ''));
            ten.forEach(function (t) { o.add(new Option(t, t, false, t === chon)); });
        }

        // TV1: nap phuong/xa theo tinh/thanh dang chon
        function napPhuong(chon) {
            var tinh = danhSach.find(function (t) { return t.FullName === oTinh.value; });
            doLuaChon(oPhuong, tinh ? 'Chọn phường/xã' : 'Chọn tỉnh/thành trước',
                tinh ? tinh.Wards.map(function (p) { return p.FullName; }).sort(function (a, b) { return a.localeCompare(b, 'vi'); }) : [], chon);
            oPhuong.disabled = !tinh;
        }

        // TV1: hien dong goi y duoi o dia chi
        function nhac(chu) {
            goiY.textContent = chu;
            goiY.classList.toggle('hidden', !chu);
        }

        // TV1: tach dia chi da luu dang "chi tiet, phuong, tinh" de chon san hai o; dia chi cu go tay thi nhac chon lai
        function tachDiaChiDaLuu() {
            if (oTinh.getAttribute('data-chon') || !oChiTiet.value.trim()) return;
            var phan = oChiTiet.value.split(',').map(function (s) { return s.trim(); });
            var tinh = phan.length >= 3 && danhSach.find(function (t) { return t.FullName === phan[phan.length - 1]; });
            var phuong = tinh && tinh.Wards.find(function (p) { return p.FullName === phan[phan.length - 2]; });
            if (!phuong) {
                nhac('Địa chỉ cũ chưa có tỉnh/thành, phường/xã theo danh sách. Hãy chọn lại và chỉ giữ số nhà, tên đường ở ô dưới.');
                return;
            }
            oTinh.setAttribute('data-chon', tinh.FullName);
            oPhuong.setAttribute('data-chon', phuong.FullName);
            oChiTiet.value = phan.slice(0, -2).join(', ');
        }

        fetch(khoi.getAttribute('data-dia-chi'))
            .then(function (r) { if (!r.ok) throw new Error(r.status); return r.json(); })
            .then(function (duLieu) {
                danhSach = duLieu;
                tachDiaChiDaLuu();
                doLuaChon(oTinh, 'Chọn tỉnh/thành', danhSach.map(function (t) { return t.FullName; }), oTinh.getAttribute('data-chon'));
                oTinh.disabled = false;
                napPhuong(oPhuong.getAttribute('data-chon'));
            })
            .catch(function () {
                doLuaChon(oTinh, 'Không tải được danh sách', []);
                doLuaChon(oPhuong, 'Không tải được danh sách', []);
                nhac('Không tải được danh sách tỉnh/phường. Hãy tải lại trang để nhập địa chỉ.');
            });

        oTinh.addEventListener('change', function () { nhac(''); napPhuong(''); });
    });
})();
