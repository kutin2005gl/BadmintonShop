using System.ComponentModel;
using BadmintonShop.Desktop;

internal static partial class Program
{
    private sealed class FrmPOSKiemBoCuc : FrmPOS
    {
        // TV1: mở cửa sổ để đo lưới mà không tải sản phẩm từ SQL Server.
        protected override void OnLoad(EventArgs e) { }
    }

    // TV1: chạy kiểm tra giỏ hàng gọn với ba DPI mô phỏng và dữ liệu không cần SQL Server.
    private static void KiemBoCucGioPOS()
    {
        foreach (int dpi in new[] { 96, 120, 144 })
            Test($"POS cart compact row geometry and single scroll region at {dpi * 100 / 96}%", () => KiemDongGioPOS(dpi));
    }

    // TV1: tọa độ của control trong vùng client của form, cộng dồn Bounds các cấp cha (chạy được khi chưa Show vì không cần handle).
    private static Rectangle TrongForm(Control c, Control form)
    {
        var r = c.Bounds;
        for (var p = c.Parent; p != null && p != form; p = p.Parent) r.Offset(p.Left, p.Top);
        return r;
    }

    // TV1: kiểm tra lưới thật của FrmPOS (không gọi Show): dòng gọn, một vùng cuộn duy nhất, tối thiểu 6 dòng ở cửa sổ ~1080p, không chồng chéo.
    private static void KiemDongGioPOS(int dpi)
    {
        // TV1: quy đổi kích thước logic sang pixel tại DPI mô phỏng.
        int S(int value) => (int)Math.Round(value * dpi / 96f);
        using var form = new FrmPOSKiemBoCuc();
        var cart = Controls(form).OfType<LuoiGioPOS>().Single();
        var fixture = new BindingList<DongPOS>();
        cart.DataSource = fixture;

        // FrmMain cũng áp dụng theme lần nữa trước khi mở form; tạo handle + bố cục thay cho Show để chạy được trên CI.
        ShopTheme.Apply(form);
        int fs(int v) => form.LogicalToDeviceUnits(v);
        form.ClientSize = new Size(fs(1920), fs(1000));
        _ = form.Handle;
        form.PerformLayout();
        for (int pass = 0; pass < 3; pass++) foreach (Control c in Controls(form).Reverse()) c.PerformLayout();
        form.PerformLayout();
        Eq(DataGridViewAutoSizeRowsMode.None, cart.AutoSizeRowsMode);
        Eq(ScrollBars.Vertical, cart.ScrollBars);
        Eq(DockStyle.Fill, cart.Dock);

        using var bitmap = new Bitmap(1, 1);
        bitmap.SetResolution(dpi, dpi);
        using var g = Graphics.FromImage(bitmap);
        Eq((float)dpi, g.DpiY);
        for (int i = 1; i <= 9; i++)
        {
            fixture.Add(new DongPOS
            {
                MaSP = i, TenSP = $"Áo thi đấu kiểm thử {i}", SoLuong = 2,
                DonGia = 790000m, GiamGia = i % 2 == 0 ? 0m : 10m,
                ThanhTien = i % 2 == 0 ? 1580000m : 1422000m
            });
        }
        Eq(fixture.Count, cart.Rows.Count);
        cart.CapNhatChieuCao(g, S);

        // dòng gọn: cao ~44-56 logic, không lớn hơn dòng cũ (đã 2 tầng) và vừa đủ chứa 2 dòng chữ + bộ −/+
        int cao = VeGioPOS.BoCuc(g, S, new Rectangle(0, 0, S(360), 0)).Cao;
        True(cao >= S(44) && cao <= S(56));
        Eq(cao, cart.RowTemplate.Height);

        // hình học từng dòng: mọi vùng nằm trong ô, vùng nội dung không đè nhau
        for (int i = 0; i < fixture.Count; i++)
        {
            var cell = new Rectangle(0, i * cao, S(360), cao);
            foreach (bool coGiam in new[] { true, false })
            {
                var layout = VeGioPOS.BoCuc(g, S, cell, coGiam);
                Eq(cao, layout.Cao);
                var content = new List<Rectangle> { layout.Anh, layout.Ten, layout.Gia, layout.Tong, layout.Tru, layout.So, layout.Cong, layout.Xoa };
                if (coGiam) content.Add(layout.Giam);
                for (int j = 0; j < content.Count; j++)
                {
                    True(content[j].Width > 0 && content[j].Height > 0 && cell.Contains(content[j]));
                    for (int k = j + 1; k < content.Count; k++)
                        True(!content[j].IntersectsWith(content[k]));
                }
            }
        }

        // một vùng cuộn duy nhất: không control cha nào của giỏ tự cuộn; chỉ lưới có thanh cuộn dọc
        for (Control? p = cart.Parent; p != null; p = p.Parent)
            True(p is not ScrollableControl { AutoScroll: true });

        // ~1080p: phần cố định ngoài danh sách (đầu giỏ + voucher + tổng + thu tiền + nút + lề) phải chừa chỗ cho ít nhất 6 dòng trong cửa sổ cao 1000 logic;
        // tính theo chiều cao thật của lưới nên đúng cả khi màn hình CI nhỏ làm Windows thu cửa sổ lại.
        int cheDong = form.ClientSize.Height - cart.ClientSize.Height;
        True(cheDong + 6 * cart.RowTemplate.Height <= fs(1000));
        if (cart.ClientSize.Height < 2 * cart.RowTemplate.Height)
        {
            Ghi($"SKIP POS overlap {dpi * 100 / 96}%: cửa sổ chỉ cao {form.ClientSize.Height}px — màn hình {Screen.PrimaryScreen?.Bounds.Height}px quá nhỏ");
            return;
        }
        int dong = cart.ClientSize.Height / cart.RowTemplate.Height;
        True(dong >= 2);
        // phần đáy (voucher, tiền khách đưa, nút) nằm trọn trong cửa sổ và không đè lên danh sách dòng
        var vungGio = TrongForm(cart, form);
        True(form.ClientRectangle.Contains(vungGio));
        foreach (Control c in Controls(form).Where(c => (c is Button { Text: "Thanh toán" or "← Tiếp tục mua sắm" or "← Tiếp tục" or "In lại hóa đơn" or "Áp dụng" } ||
                     c is TextBox { AccessibleName: "Mã voucher" } || c is NumericUpDown { AccessibleName: "Tiền khách đưa" } ||
                     c is Label { AccessibleName: "Tổng thanh toán" })))
        {
            var vung = TrongForm(c, form);
            True(form.ClientRectangle.Contains(vung));
            True(!vung.IntersectsWith(vungGio));
        }

        fixture.Clear();
        Eq(0, cart.RowCount);
    }
}
