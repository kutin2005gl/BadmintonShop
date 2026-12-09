using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: dòng chip điều kiện đang lọc dưới thanh lọc (mockup "Thanh bộ lọc trên bảng đơn hàng"):
// mỗi điều kiện một chip "Trạng thái: Chờ xác nhận hoặc Đang giao ×", bấm × bỏ riêng điều kiện đó; "Xóa tất cả" bỏ hết.
internal static class ThanhDieuKien
{
    public static void Ve(FlowLayoutPanel o, IReadOnlyList<DieuKienDangBat> ds, Action daDoi)
    {
        o.SuspendLayout();
        foreach (Control c in o.Controls.Cast<Control>().ToArray()) { o.Controls.Remove(c); c.Dispose(); }
        int S(int v) => o.LogicalToDeviceUnits(v);
        o.Controls.Add(new Label { Text = "Đang lọc:", AutoSize = true, ForeColor = ShopTheme.Muted, Margin = new Padding(0, S(6), S(8), 0) });
        foreach (var d in ds)
        {
            var chip = new Button
            {
                Text = d.Nhan + "  ×", AutoSize = true, FlatStyle = FlatStyle.Flat, UseMnemonic = false, Cursor = Cursors.Hand,
                BackColor = Color.FromArgb(232, 240, 254), ForeColor = Color.FromArgb(29, 78, 216), Margin = new Padding(0, 0, S(6), S(4)),
                AccessibleName = "Bỏ điều kiện " + d.Nhan,
            };
            chip.FlatAppearance.BorderSize = 0;
            chip.Click += (_, _) => o.BeginInvoke(() => { d.Bo(); daDoi(); });   // vẽ lại sau khi xong sự kiện bấm (chip bị thay)
            o.Controls.Add(chip);
        }
        var xoa = new LinkLabel { Text = "Xóa tất cả", AutoSize = true, Margin = new Padding(S(4), S(6), 0, 0), LinkColor = ShopTheme.Danger, ActiveLinkColor = ShopTheme.Danger };
        xoa.LinkClicked += (_, _) => o.BeginInvoke(() => { foreach (var d in ds) d.Bo(); daDoi(); });
        o.Controls.Add(xoa);
        o.Visible = ds.Count > 0;
        o.ResumeLayout(true);
    }
}
