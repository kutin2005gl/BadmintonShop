using System.Data;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

internal sealed class FrmLocNangCaoKhachHang : Form
{
    private static readonly string[] Truong = ["DiaChi", "NgayDangKy", "TongMua", "SoDon", "TrangThai"];
    private static readonly string[] TenTruong = ["Thành phố / Địa chỉ", "Ngày đăng ký", "Tổng tiền đơn hoàn thành", "Số đơn", "Trạng thái"];
    private static readonly string[] TrangThai = ["Hoạt động", "Đã khóa"];

    public Func<DataRow, bool>? KetQua { get; private set; }
    public string MoTa { get; private set; } = "";

    // TV1: Tạo hộp lọc với nhóm hai điều kiện và một điều kiện ghép ngoài nhóm.
    public FrmLocNangCaoKhachHang(DataTable nguon)
    {
        Text = "Lọc nâng cao khách hàng";
        ClientSize = new Size(770, 330);
        MinimumSize = Size;
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterParent;

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(12), AutoScroll = true,
            FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        var noiNhom = Sv4Ui.Chon("AND", "OR");
        var noiNgoai = Sv4Ui.Chon("AND", "OR");
        noiNhom.Width = noiNgoai.Width = 72;
        var dungHai = new CheckBox { Text = "Dùng (2)", AutoSize = true };
        var dungBa = new CheckBox { Text = "Dùng (3)", AutoSize = true };
        var phuDinhNhom = new CheckBox { Text = "NOT nhóm (1, 2)", AutoSize = true };
        var nhom = new GroupBox { Text = "Nhóm điều kiện (1, 2)", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var trongNhom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        nhom.Controls.Add(trongNhom);

        var mot = TaoDong(1);
        var hai = TaoDong(2);
        var ba = TaoDong(3);
        trongNhom.Controls.AddRange([mot.Dong, Hang(dungHai, noiNhom, phuDinhNhom), hai.Dong]);
        dungHai.CheckedChanged += (_, _) => hai.Dong.Enabled = noiNhom.Enabled = dungHai.Checked;
        dungBa.CheckedChanged += (_, _) => ba.Dong.Enabled = noiNgoai.Enabled = dungBa.Checked;
        hai.Dong.Enabled = noiNhom.Enabled = ba.Dong.Enabled = noiNgoai.Enabled = false;

        var mau = Sv4Ui.Nut("TP.HCM hoặc Hà Nội", () =>
        {
            dungHai.Checked = dungBa.Checked = true;
            phuDinhNhom.Checked = false;
            noiNhom.SelectedItem = noiNgoai.SelectedItem = "OR";
            mot.Truong.SelectedIndex = hai.Truong.SelectedIndex = ba.Truong.SelectedIndex = 0;
            mot.ToanTu.SelectedItem = hai.ToanTu.SelectedItem = ba.ToanTu.SelectedItem = LocNangCao.Chua;
            mot.GiaTri.Text = "TP.HCM";
            hai.GiaTri.Text = "Hồ Chí Minh";
            ba.GiaTri.Text = "Hà Nội";
            mot.Not.Checked = hai.Not.Checked = ba.Not.Checked = false;
        });
        var apDung = Sv4Ui.Nut("Áp dụng", () =>
        {
            try
            {
                (KetQua, MoTa) = LocKhachHang.Tao(nguon, DocDong(mot), dungHai.Checked ? DocDong(hai) : null,
                    noiNhom.Text, phuDinhNhom.Checked, dungBa.Checked ? DocDong(ba) : null, noiNgoai.Text);
                DialogResult = DialogResult.OK;
            }
            catch (ArgumentException ex) { MessageBox.Show(this, ex.Message, "Bộ lọc khách hàng"); }
        });
        var huy = Sv4Ui.Nut("Hủy", () => DialogResult = DialogResult.Cancel);
        AcceptButton = apDung;
        CancelButton = huy;
        panel.Controls.AddRange([nhom, Hang(dungBa, noiNgoai), ba.Dong, Hang(mau, apDung, huy)]);
        Controls.Add(panel);
        ShopTheme.Apply(this);
    }

    // TV1: Tạo hàng nhập và giới hạn toán tử, giá trị theo trường được chọn.
    private static (FlowLayoutPanel Dong, ComboBox Truong, ComboBox ToanTu, TextBox GiaTri, ComboBox TrangThai, CheckBox Not) TaoDong(int so)
    {
        var truong = Sv4Ui.Chon(TenTruong);
        truong.Width = 172;
        var toanTu = Sv4Ui.Chon();
        toanTu.Width = 75;
        var giaTri = new TextBox { Width = 235, Margin = new Padding(4) };
        var trangThai = Sv4Ui.Chon(TrangThai);
        trangThai.Width = giaTri.Width;
        var not = new CheckBox { Text = "NOT", AutoSize = true };
        var dong = Hang(Sv4Ui.Nhan($"({so})"), truong, toanTu, giaTri, trangThai, not);

        // TV1: Cập nhật ô nhập và toán tử khi đổi trường.
        void CapNhatTruong()
        {
            int i = truong.SelectedIndex;
            bool laTrangThai = i == 4;
            string[] cacToanTu = i switch
            {
                0 => [LocNangCao.Chua, "=", "!="],
                4 => ["=", "!="],
                _ => LocNangCao.ToanTu.Where(op => op != LocNangCao.Chua).ToArray()
            };
            toanTu.Items.Clear();
            toanTu.Items.AddRange(cacToanTu);
            toanTu.SelectedIndex = 0;
            giaTri.Clear();
            giaTri.PlaceholderText = i switch { 1 => "dd/MM/yyyy", 2 => "Số tiền (đồng)", 3 => "Số đơn", _ => "Nhập địa chỉ hoặc thành phố" };
            giaTri.Visible = !laTrangThai;
            trangThai.Visible = laTrangThai;
        }

        truong.SelectedIndexChanged += (_, _) => CapNhatTruong();
        CapNhatTruong();
        return (dong, truong, toanTu, giaTri, trangThai, not);
    }

    // TV1: Đọc hàng điều kiện để biên dịch trong Core.
    private static DieuKienLoc DocDong((FlowLayoutPanel Dong, ComboBox Truong, ComboBox ToanTu, TextBox GiaTri, ComboBox TrangThai, CheckBox Not) dong)
        => new(Truong[dong.Truong.SelectedIndex], dong.ToanTu.Text,
            dong.Truong.SelectedIndex == 4 ? dong.TrangThai.Text : dong.GiaTri.Text, dong.Not.Checked);

    // TV1: Xếp các điều khiển thành một hàng tự co theo nội dung.
    private static FlowLayoutPanel Hang(params Control[] controls)
    {
        var dong = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        dong.Controls.AddRange(controls);
        return dong;
    }
}
