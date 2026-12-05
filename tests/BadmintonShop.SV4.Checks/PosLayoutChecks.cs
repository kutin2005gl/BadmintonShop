using System.ComponentModel;
using BadmintonShop.Desktop;

internal static partial class Program
{
    private sealed class FrmPOSKiemBoCuc : FrmPOS
    {
        // TV1: mở cửa sổ để đo lưới mà không tải sản phẩm từ SQL Server.
        protected override void OnLoad(EventArgs e) { }
    }

    // TV1: chạy kiểm tra giỏ hàng với ba DPI mô phỏng và dữ liệu không cần SQL Server.
    private static void KiemBoCucGioPOS()
    {
        foreach (int dpi in new[] { 96, 120, 144 })
            Test($"POS cart row geometry and scrolling at {dpi * 100 / 96}%", () => KiemDongGioPOS(dpi));
    }

    // TV1: kiểm tra lưới thật của FrmPOS sau khi áp dụng theme, đo dòng và cuộn.
    private static void KiemDongGioPOS(int dpi)
    {
        // TV1: quy đổi kích thước logic sang pixel tại DPI mô phỏng.
        int S(int value) => (int)Math.Round(value * dpi / 96f);
        using var form = new FrmPOSKiemBoCuc { Size = new Size(S(1200), S(940)) };
        var cart = Controls(form).OfType<LuoiGioPOS>().Single();
        var fixture = new BindingList<DongPOS>();
        cart.DataSource = fixture;


        // FrmMain cũng áp dụng theme lần nữa trước khi mở form.
        ShopTheme.Apply(form);
        form.Show();
        Application.DoEvents();
        Eq(DataGridViewAutoSizeRowsMode.None, cart.AutoSizeRowsMode);
        Eq(ScrollBars.Vertical, cart.ScrollBars);
        // Máy CI (windows-latest) có màn hình ảo nhỏ: Windows thu cửa sổ mô phỏng 150% lại nên ô giỏ hẹp bất thường.
        // Khi đó bỏ qua phần đo hình học (ghi rõ lý do); trên máy thật/máy dev đủ màn hình thì kiểm đầy đủ.
        if (form.Width < S(1200) * 9 / 10)
        {
            Ghi($"SKIP POS geometry {dpi * 100 / 96}%: cửa sổ chỉ {form.Width}px (cần {S(1200)}px) — màn hình {Screen.PrimaryScreen?.Bounds.Width}px quá nhỏ");
            return;
        }

        using var bitmap = new Bitmap(1, 1);
        bitmap.SetResolution(dpi, dpi);
        using var g = Graphics.FromImage(bitmap);
        Eq((float)dpi, g.DpiY);
        for (int i = 1; i <= 7; i++)
        {
            fixture.Add(new DongPOS
            {
                MaSP = i, TenSP = $"Áo thi đấu kiểm thử {i}", SoLuong = 2,
                DonGia = 790000m, GiamGia = i % 2 == 0 ? 0m : 10m,
                ThanhTien = i % 2 == 0 ? 1580000m : 1422000m
            });
        }

        Eq(fixture.Count, cart.Rows.Count);
        using (var device = cart.CreateGraphics())
        {
            var cell = cart.GetCellDisplayRectangle(0, 0, false);
            var layout = VeGioPOS.BoCuc(device, cart.LogicalToDeviceUnits, cell);
            Eq(layout.Cao, cell.Height);
        }

        cart.CapNhatChieuCao(g, S);
        True(cart.Controls.OfType<VScrollBar>().Single().Visible);
        int scrollBefore = cart.FirstDisplayedScrollingRowIndex;
        cart.FirstDisplayedScrollingRowIndex = fixture.Count - 1;
        True(cart.FirstDisplayedScrollingRowIndex > scrollBefore);
        True(cart.Rows[fixture.Count - 1].Displayed);

        for (int i = 0; i < fixture.Count; i++)
        {
            cart.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 1);
            var cell = cart.GetCellDisplayRectangle(0, i, false);
            var layout = VeGioPOS.BoCuc(g, S, cell);
            True(cell.Height >= layout.Cao);
            Eq(layout.Cao * 4, cart.ClientSize.Height);
            var content = new[] { layout.Anh, layout.Ten, layout.Gia, layout.Giam, layout.Tong, layout.Tru, layout.Cong };
            for (int j = 0; j < content.Length; j++)
            {
                True(content[j].Width > 0 && content[j].Height > 0 && cell.Contains(content[j]));
                for (int k = j + 1; k < content.Length; k++)
                    True(!content[j].IntersectsWith(content[k]));
            }
            if (i > 0)
            {
                var previous = cart.GetCellDisplayRectangle(0, i - 1, false);
                True(previous.Height > 0 && previous.Bottom <= cell.Top);
            }
        }

        fixture.Clear();
        Eq(0, cart.RowCount);
        Eq(cart.RowTemplate.Height, cart.Height);
    }
}
