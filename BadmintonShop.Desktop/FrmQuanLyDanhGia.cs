using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop
{
    // SV2: duyệt đánh giá; giao diện theo bản thiết kế: tab trạng thái, lọc số sao, bảng có ô chọn và nút duyệt / từ chối từng dòng
    public partial class FrmQuanLyDanhGia : Form, ITrangCoTieuDe
    {
        private static readonly string[] CacTab = { "Chờ duyệt", "Đã duyệt", "Từ chối", "Tất cả" };
        private readonly DanhGiaRepository _repository = new();

        private DataGridView dgvDanhGia = null!;
        private ThanhTab tabs = null!;
        private ChonMuc locSao = null!;
        private readonly Button btnDuyet;
        private readonly Button btnTuChoi;

        private List<DanhGia> tatCa = new();
        private Dictionary<int, string> tenSP = new(), tenKH = new();
        private readonly HashSet<int> daChon = new();   // MaDG đang tích chọn
        private bool daNap;

        public string? PhuDe => !daNap ? null : $"{tatCa.Count:N0} đánh giá · {tatCa.Count(x => x.TrangThai == "Chờ duyệt"):N0} đang chờ duyệt";
        public IReadOnlyList<Control> NutTieuDe => new Control[] { btnTuChoi, btnDuyet };
        public event EventHandler? TieuDeDoi;
        private int S(int v) => LogicalToDeviceUnits(v);

        public FrmQuanLyDanhGia()
        {
            InitializeComponent();
            btnDuyet = ShopTheme.Nut(new Button { Text = "Duyệt đã chọn" }, ShopTheme.KieuNut.Chinh, "");
            btnDuyet.Click += (_, _) => CapNhatTrangThai("Đã duyệt");
            btnTuChoi = ShopTheme.Nut(new Button { Text = "Từ chối" }, ShopTheme.KieuNut.Nguy, "");
            btnTuChoi.Click += (_, _) => CapNhatTrangThai("Từ chối");
            TaoGiaoDien();
        }

        private void TaoGiaoDien()
        {
            Text = "Đánh giá sản phẩm";
            MinimumSize = new Size(800, 500);
            BackColor = ShopTheme.Background;
            Padding = new Padding(S(32), 0, S(28), S(16));

            tabs = new ThanhTab(CacTab) { Dock = DockStyle.Fill, BackColor = ShopTheme.Background };
            tabs.DaChon += (_, _) => { daChon.Clear(); GanBang(); };
            locSao = new ChonMuc("Mọi số sao", "5 sao", "4 sao", "3 sao", "2 sao", "1 sao") { Dock = DockStyle.Right };
            locSao.DaChon += (_, _) => { daChon.Clear(); GanBang(); };
            var btnLamMoi = ShopTheme.Nut(new Button { Text = "Làm mới", Dock = DockStyle.Right }, ShopTheme.KieuNut.Chu, "");
            btnLamMoi.Click += (_, _) => TaiDanhSach();
            var thanhLoc = new Panel { Dock = DockStyle.Top, Height = S(50), BackColor = ShopTheme.Background };
            thanhLoc.Controls.Add(tabs);
            thanhLoc.Controls.Add(btnLamMoi);
            thanhLoc.Controls.Add(locSao);

            dgvDanhGia = LuoiTrang.Tao();
            dgvDanhGia.AutoGenerateColumns = false;
            foreach (var (ten, thuocTinh) in new[] { ("Chon", ""), ("NoiDung", "NoiDung"), ("SoSao", "SoSao"), ("NgayDanhGia", "NgayDanhGia"), ("TrangThai", "TrangThai"), ("Duyet", ""), ("Bo", "") })
                dgvDanhGia.Columns.Add(new DataGridViewTextBoxColumn { Name = ten, DataPropertyName = thuocTinh, ReadOnly = true });
            dgvDanhGia.Columns["NgayDanhGia"]!.DefaultCellStyle.Format = "dd/MM/yyyy";
            dgvDanhGia.DataBindingComplete += (_, _) => DinhDangCot();
            dgvDanhGia.CellPainting += VeO;
            dgvDanhGia.CellClick += (_, e) => BamO(e.RowIndex, e.ColumnIndex);
            dgvDanhGia.CellMouseEnter += (_, e) => dgvDanhGia.Cursor = e.RowIndex >= 0 && e.ColumnIndex >= 0 && dgvDanhGia.Columns[e.ColumnIndex].Name is "Chon" or "Duyet" or "Bo" ? Cursors.Hand : Cursors.Default;
            dgvDanhGia.CellToolTipTextNeeded += (_, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || dgvDanhGia.Rows[e.RowIndex].DataBoundItem is not DanhGia d) return;
                e.ToolTipText = dgvDanhGia.Columns[e.ColumnIndex].Name switch { "NoiDung" => d.NoiDung ?? "", "Duyet" => "Duyệt", "Bo" => "Từ chối", _ => e.ToolTipText };
            };
            dgvDanhGia.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Space || dgvDanhGia.CurrentRow?.DataBoundItem is not DanhGia d) return;
                DoiChon(d); e.Handled = true;
            };
            var theBang = new TheTrang { Dock = DockStyle.Fill, Padding = new Padding(1, S(6), 1, S(6)) };
            theBang.Controls.Add(dgvDanhGia);

            var meo = new Label
            {
                Dock = DockStyle.Bottom, Height = S(44), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(S(14), 0, 0, 0), AutoEllipsis = true,
                BackColor = ShopTheme.DangerBg, ForeColor = ShopTheme.Danger, Text = "Mẹo: đánh giá chứa đường link hoặc số Zalo thường là spam — nên từ chối."
            };

            Controls.Add(theBang);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = S(12) });
            Controls.Add(meo);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = S(12) });
            Controls.Add(thanhLoc);
            ShopTheme.Apply(this);
        }

        // TV1: khi mo form kiem tra lai quyen (CDX-03) roi tai danh sach danh gia
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (DesignMode || !QuyenForm.KiemTraKhiMo(this, ChucNang.ThongKeBinhLuan)) return;   // CDX-03
            TaiDanhSach();
        }

        // TV1: tai danh sach danh gia + ten san pham / khach hang; loi CSDL hien thong bao chung (CDX-15)
        private void TaiDanhSach()
        {
            try
            {
                tatCa = _repository.LayTatCa();
                // tên sản phẩm / khách hàng chỉ để hiển thị
                tenSP = new SanPhamRepository().LayDanhSachHienThi().Rows.Cast<System.Data.DataRow>().ToDictionary(r => (int)r["MaSP"], r => (string)r["TenSP"]);
                tenKH = new KhachHangRepository().LayDanhSach().Rows.Cast<System.Data.DataRow>().ToDictionary(r => (int)r["MaKH"], r => (string)r["HoTen"]);
                daNap = true;
                daChon.Clear();
                GanBang();
                TieuDeDoi?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Không thể tải danh sách đánh giá:\n"
                    + LoiCsdl.ThongBao(ex),
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void GanBang()
        {
            for (int i = 0; i < CacTab.Length; i++)
                tabs.DatSo(CacTab[i], i == 3 ? tatCa.Count : tatCa.Count(x => x.TrangThai == CacTab[i]));
            int sao = locSao.Chon == 0 ? 0 : 6 - locSao.Chon;
            dgvDanhGia.DataSource = tatCa
                .Where(x => (tabs.Chon == 3 || x.TrangThai == CacTab[tabs.Chon]) && (sao == 0 || x.SoSao == sao))
                .ToList();
            DinhDangCot();
            CapNhatNut();
        }

        private void CapNhatNut()
        {
            btnDuyet.Text = daChon.Count > 0 ? $"Duyệt đã chọn ({daChon.Count})" : "Duyệt đã chọn";
            btnDuyet.Invalidate();
        }

        private void DinhDangCot()
        {
            LuoiTrang.DinhDang(dgvDanhGia, 66, ("Chon", "", 0, 52, false), ("NoiDung", "Nội dung đánh giá", 100, 260, false),
                ("SoSao", "Số sao", 0, 128, false), ("NgayDanhGia", "Ngày", 0, 122, false), ("TrangThai", "Trạng thái", 0, 138, false),
                ("Duyet", "", 0, 44, false), ("Bo", "", 0, 52, false));
            // định dạng chung của lưới hiện cả giờ nên đặt lại ở đây
            if (dgvDanhGia.Columns.Contains("NgayDanhGia")) dgvDanhGia.Columns["NgayDanhGia"]!.DefaultCellStyle.Format = "dd/MM/yyyy";
        }

        private void VeO(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics == null || dgvDanhGia.Rows[e.RowIndex].DataBoundItem is not DanhGia d) return;
            var cot = dgvDanhGia.Columns[e.ColumnIndex].Name;
            if (cot is not ("Chon" or "NoiDung" or "SoSao" or "Duyet" or "Bo")) return;
            var t = ShopTheme.Current; var cb = e.CellBounds; bool cho = d.TrangThai == "Chờ duyệt";
            var g = LuoiTrang.BatDau(dgvDanhGia, e, cot == "Chon");
            switch (cot)
            {
                case "Chon":
                    if (cho)
                    {
                        int o = S(18); var r = new Rectangle(cb.X + S(18), cb.Y + (cb.Height - o) / 2, o, o);
                        bool chon = daChon.Contains(d.MaDG);
                        using (var path = ShopTheme.BoGoc(r, S(4)))
                        {
                            using (var b = new SolidBrush(chon ? t.Accent : t.Surface)) g.FillPath(b, path);
                            using var p = new Pen(chon ? t.Accent : Color.FromArgb(185, 192, 204)); g.DrawPath(p, path);
                        }
                        if (chon) LuoiTrang.BieuTuong(g, "", r, Color.White, 9f);
                    }
                    break;
                case "NoiDung":
                {
                    var f1 = ShopTheme.Face("Segoe UI", 10.5f); var f2 = ShopTheme.Face("Segoe UI", 9.5f);
                    int x = cb.X + S(8), w = cb.Width - S(14), y = cb.Y + (cb.Height - LuoiTrang.CaoChu(g, f1) - LuoiTrang.CaoChu(g, f2) - S(2)) / 2;
                    var noiDung = string.IsNullOrWhiteSpace(d.NoiDung) ? "(Không có nội dung)" : d.NoiDung.ReplaceLineEndings(" ");
                    TextRenderer.DrawText(g, noiDung, f1, new Rectangle(x, y, w, LuoiTrang.CaoChu(g, f1)), t.Ink, LuoiTrang.Chu);
                    TextRenderer.DrawText(g, $"{tenSP.GetValueOrDefault(d.MaSP, "Mã SP " + d.MaSP)} · {tenKH.GetValueOrDefault(d.MaKH, "Mã KH " + d.MaKH)}", f2,
                        new Rectangle(x, y + LuoiTrang.CaoChu(g, f1) + S(2), w, LuoiTrang.CaoChu(g, f2)), t.Muted, LuoiTrang.Chu);
                    break;
                }
                case "SoSao":
                {
                    int o = S(20);
                    for (int i = 0; i < 5; i++)
                        LuoiTrang.BieuTuong(g, i < d.SoSao ? "" : "", new Rectangle(cb.X + S(8) + i * o, cb.Y, o, cb.Height),
                            i < d.SoSao ? Color.FromArgb(247, 144, 9) : Color.FromArgb(200, 206, 216), 11f);
                    break;
                }
                default:
                    if (cho) LuoiTrang.BieuTuong(g, cot == "Duyet" ? "" : "", cb, t.Muted);
                    break;
            }
            LuoiTrang.KetThuc(e);
        }

        private void DoiChon(DanhGia d)
        {
            if (d.TrangThai != "Chờ duyệt") return;
            if (!daChon.Remove(d.MaDG)) daChon.Add(d.MaDG);
            dgvDanhGia.Invalidate();
            CapNhatNut();
        }

        private void BamO(int row, int col)
        {
            if (row < 0 || col < 0 || dgvDanhGia.Rows[row].DataBoundItem is not DanhGia d) return;
            var cot = dgvDanhGia.Columns[col].Name;
            if (cot == "Chon") DoiChon(d);
            else if (cot is "Duyet" or "Bo" && d.TrangThai == "Chờ duyệt")
                XuLy(new List<DanhGia> { d }, cot == "Duyet" ? "Đã duyệt" : "Từ chối");
        }

        // Nút ở tiêu đề: xử lý các dòng đã tích; chưa tích dòng nào thì xử lý dòng đang chọn
        private void CapNhatTrangThai(string trangThaiMoi)
        {
            var ds = tatCa.Where(x => daChon.Contains(x.MaDG)).ToList();
            if (ds.Count == 0 && dgvDanhGia.CurrentRow?.DataBoundItem is DanhGia dangChon) ds.Add(dangChon);

            if (ds.Count == 0)
            {
                MessageBox.Show(
                    "Vui lòng chọn một đánh giá.",
                    "Thông báo",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                return;
            }
            XuLy(ds, trangThaiMoi);
        }

        // TV1: duyet / tu choi cac danh gia cho duyet, phai qua QuyenForm.DuQuyen (CDX-03) va hien loi CSDL qua LoiCsdl (CDX-15)
        private void XuLy(List<DanhGia> ds, string trangThaiMoi)
        {
            if (!QuyenForm.DuQuyen(ChucNang.ThongKeBinhLuan)) return;   // CDX-03: doi chieu lai tai khoan / vai tro truoc khi duyet / tu choi
            if (ds.Any(x => x.TrangThai != "Chờ duyệt"))
            {
                MessageBox.Show(
                    "Chỉ có thể xử lý đánh giá đang chờ duyệt.",
                    "Thông báo",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            string hanhDong = trangThaiMoi == "Đã duyệt"
                ? "duyệt"
                : "từ chối";
            string doiTuong = ds.Count == 1 ? $"đánh giá #{ds[0].MaDG}" : $"{ds.Count} đánh giá đã chọn";

            var xacNhan = MessageBox.Show(
                $"Bạn có chắc muốn {hanhDong} {doiTuong}?",
                "Xác nhận",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (xacNhan != DialogResult.Yes)
                return;

            try
            {
                // CDX-12: moi dong chi cap nhat khi van "Cho duyet" va dung ban admin da xem (NgayDanhGia luc tai danh sach)
                int xungDot = 0;
                foreach (var d in ds)
                    if (!_repository.CapNhatTrangThai(d.MaDG, trangThaiMoi, d.NgayDanhGia))
                        xungDot++;

                if (xungDot == 0)
                    MessageBox.Show(
                        "Cập nhật trạng thái thành công!",
                        "Thành công",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                else
                    MessageBox.Show(
                        (xungDot == ds.Count ? "" : $"Đã xử lý {ds.Count - xungDot}/{ds.Count} đánh giá. ")
                        + $"{xungDot} đánh giá không được cập nhật: " + DanhGiaRepository.ThongBaoXungDot,
                        "Xung đột dữ liệu",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Không thể cập nhật đánh giá:\n"
                    + LoiCsdl.ThongBao(ex),
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
            // tải lại cả khi lỗi giữa chừng để thấy dòng nào đã đổi
            TaiDanhSach();
        }
    }
}
