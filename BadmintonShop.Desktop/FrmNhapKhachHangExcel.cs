using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: cua so nhap khach hang tu Excel (cung cach lam voi Nhap san pham tu Excel): tai mau -> chon file / xem truoc -> xac nhan nhap
public sealed class FrmNhapKhachHangExcel : Form
{
    private const ChucNang Quyen = ChucNang.DonHangPOS;
    private readonly DataGridView grid = Sv4Ui.Luoi();
    private readonly Label status = Sv4Ui.Nhan("Chỉ thêm khách hàng mới. File có lỗi sẽ không ghi dòng nào.");
    private DataTable? existing;
    private XemTruocNhapKhach? preview;
    private readonly Button save;
    public bool DaNhap { get; private set; }

    public FrmNhapKhachHangExcel()
    {
        Text = "Nhập khách hàng từ Excel"; Size = new Size(1100, 680); MinimumSize = new Size(900, 520); StartPosition = FormStartPosition.CenterParent;
        save = Sv4Ui.Nut("Xác nhận nhập", Luu); save.Enabled = false;
        var bar = Sv4Ui.ThanhCongCu(110);
        bar.Controls.AddRange([Sv4Ui.Nut("Tải mẫu", Mau), Sv4Ui.Nut("Chọn file / xem trước", Chon), save, status]);
        Controls.Add(grid); Controls.Add(bar); ShopTheme.Apply(this);
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (!QuyenForm.KiemTraKhiMo(this, Quyen)) return;
        await ShopTheme.Load(this, () => new KhachHangRepository().LayDanhSach(), data => existing = data);
    }

    private void Mau() => Sv4Ui.Chay(this, Quyen, () =>
    {
        using var dialog = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = "MauNhapKhachHang.xlsx" };
        if (dialog.ShowDialog(this) == DialogResult.OK) NhapKhachHangExcel.TaoMau(dialog.FileName);
    });

    private void Chon() => Sv4Ui.Chay(this, Quyen, () =>
    {
        if (existing == null) throw new InvalidOperationException("Hãy đợi tải danh sách khách hàng.");
        using var dialog = new OpenFileDialog { Filter = "Excel|*.xlsx" };
        if (dialog.ShowDialog(this) == DialogResult.OK) Doc(dialog.FileName);
    });

    private async void Doc(string path)
    {
        preview = null; save.Enabled = false; grid.DataSource = null; status.Text = "";
        await ShopTheme.Load(this, () => NhapKhachHangExcel.Doc(path, existing!), result =>
        {
            preview = result; grid.DataSource = result.Bang;
            status.Text = $"{result.Bang.Rows.Count} dòng; {result.Loi.Count} lỗi. " +
                (result.Loi.Count == 0 ? "Kiểm tra bảng rồi xác nhận nhập." : "Sửa các ô trong file và chọn lại; chưa ghi dữ liệu.");
        });
        save.Enabled = preview is { Loi.Count: 0 };
    }

    private void Luu() => Sv4Ui.Chay(this, Quyen, () =>
    {
        if (preview == null || preview.Loi.Count > 0) throw new ArgumentException("Hãy chọn file hợp lệ và xem trước.");
        if (Sv4Ui.XacNhan(this, $"Thêm mới {preview.KhachHang.Count} khách hàng? Không sửa khách hàng đã có.")) Ghi(preview);
    });

    private async void Ghi(XemTruocNhapKhach selected)
    {
        var success = await ShopTheme.Load(this, () => NhapKhachHangExcel.Luu(selected), count =>
        { DaNhap = true; status.Text = $"Đã thêm {count} khách hàng. Đóng cửa sổ để làm mới danh sách."; preview = null; });
        save.Enabled = !success && preview is { Loi.Count: 0 };
    }
}
