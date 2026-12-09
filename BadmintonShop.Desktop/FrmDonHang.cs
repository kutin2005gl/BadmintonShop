using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: màn Quản lý đơn hàng theo bản thiết kế Figma: tab trạng thái có số đếm, thanh lọc, bảng đơn phân trang,
// panel chi tiết bên phải (tiến trình, sản phẩm, tổng tiền, khách hàng, nút thao tác). Nghiệp vụ giữ nguyên bản SV4.
public class FrmDonHang : Form, ITrangCoTieuDe
{
    private const int CoTrang = 12;
    private static readonly string[] TabTrangThai = ["Tất cả", .. QuyTacBanHang.TrangThaiDon];
    private static readonly string[] TenKenh = ["Mọi kênh", "Online", "Tại quầy"];

    private DataGridView grid=null!;private DateTimePicker tu=null!,den=null!;private OTimKiem tim=null!;private ThanhTab tabs=null!;
    private Button nutKhoang=null!,nutKenh=null!,nutLoc=null!;private Panel khungNgay=null!;private string? kenh;
    private Label hienThi=null!;private FlowLayoutPanel trang=null!,dongLoc=null!;private int trangHienTai;
    private readonly System.Windows.Forms.Timer hoanTim=new() { Interval=250 };

    private Panel detailBody=null!;private Label emptyState=null!,maHd=null!,meta=null!,thongTin=null!,spTieuDe=null!,spSoMon=null!,lyDo=null!;
    private HuyHieu badge=null!;private BuocDon buoc=null!;private FlowLayoutPanel cards=null!;private Button xemTatCa=null!;
    private KhoiTien tomTat=null!;private KhoiKhach khach=null!;private Button nutChinh=null!,nutIn=null!,nutHuy=null!;
    private Panel khachKhoi=null!,dau=null!;private DataTable? chiTietHienTai;private bool moRong;

    private readonly Button nutXuat,nutTaoDon;
    private int detailVersion;private bool binding;
    private const ChucNang Quyen=ChucNang.DonHangPOS;
    private readonly BoNhoPhien<int,DataTable> details=new(BoNhoPhien<int,int>.ThoiHanMacDinh);
    private readonly BoNhoPhien<(DateTime,DateTime),DataTable> lists=new(BoNhoPhien<int,int>.ThoiHanMacDinh);
    private DataTable? source;
    private readonly LocDonHang locDH=new();   // cửa sổ "Bộ lọc đơn hàng" (plan mục 5)
    private int soDonLoc;private DateTime? capNhat;

    public string? PhuDe
    {
        get
        {
            if(source==null)return null;
            bool macDinh=tu.Value.Date==DateTime.Today.AddMonths(-12) && den.Value.Date==DateTime.Today;
            var ky=macDinh?"trong 12 tháng gần nhất":$"từ {tu.Value:dd/MM/yyyy} đến {den.Value:dd/MM/yyyy}";
            return $"{source.Rows.Count} đơn {ky}"+(capNhat is DateTime t?$" · cập nhật lúc {t:HH:mm}":"");
        }
    }
    public IReadOnlyList<Control> NutTieuDe => [nutXuat,nutTaoDon];
    public event EventHandler? TieuDeDoi;

    public FrmDonHang()
    {
        nutXuat=ShopTheme.Nut(new Button { Text="Xuất PDF" },ShopTheme.KieuNut.Phu,"");nutXuat.Click+=(_,_)=>Chay(Xuat);
        nutTaoDon=ShopTheme.Nut(new Button { Text="Tạo đơn tại quầy" },ShopTheme.KieuNut.Chinh,"");
        nutTaoDon.Click+=(_,_)=>Application.OpenForms.OfType<FrmMain>().FirstOrDefault()?.MoTrangPOS();
        InitializeComponent();
    }

    private int S(int v)=>LogicalToDeviceUnits(v);

    private void InitializeComponent()
    {
        Text="Quản lý đơn hàng";Size=new Size(1250,800);MinimumSize=new Size(900,540);AutoScaleMode=AutoScaleMode.Font;
        BackColor=ShopTheme.Background;Padding=new Padding(S(32),0,S(28),S(16));

        var root=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=ShopTheme.Background,Margin=Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(390)));
        // panel chi tiết rộng ~30% vùng trang, trong khoảng 340–440px
        root.Resize+=(_,_)=>root.ColumnStyles[1].Width=Math.Clamp(root.Width*3/10,S(340),S(440));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));

        // ---- cột trái: tab, thanh lọc, bảng ----
        var trai=new Panel { Dock=DockStyle.Fill,BackColor=ShopTheme.Background,Margin=new Padding(0,0,S(20),0) };
        tabs=new ThanhTab(TabTrangThai) { Dock=DockStyle.Top };tabs.DaChon+=(_,_)=> { trangHienTai=0;ApDungLoc(); };

        tim=new OTimKiem("Tìm mã đơn, tên khách, SĐT…") { Width=S(300) };
        tim.Hop.TextChanged+=(_,_)=> { hoanTim.Stop();hoanTim.Start(); };
        hoanTim.Tick+=(_,_)=> { hoanTim.Stop();trangHienTai=0;ApDungLoc(); };

        tu=new DateTimePicker { Width=S(140),Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",Value=DateTime.Today.AddMonths(-12) };
        den=new DateTimePicker { Width=S(140),Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy" };
        nutKhoang=ShopTheme.Nut(new Button(),ShopTheme.KieuNut.Phu,"");DatChuKhoang();
        nutKhoang.Click+=(_,_)=>MoKhungNgay();
        khungNgay=DungKhungNgay();
        tu.ValueChanged+=(_,_)=>DatChuKhoang();den.ValueChanged+=(_,_)=>DatChuKhoang();

        nutKenh=ShopTheme.Nut(new Button { Text="Mọi kênh" },ShopTheme.KieuNut.Phu,"");
        var menuKenh=new ContextMenuStrip();
        foreach(var k in TenKenh) menuKenh.Items.Add(k,null,(_,_)=> { kenh=k=="Mọi kênh"?null:k;nutKenh.Text=k;trangHienTai=0;ApDungLoc(); });
        nutKenh.Click+=(_,_)=>menuKenh.Show(nutKenh,new Point(0,nutKenh.Height+2));

        nutLoc=ShopTheme.Nut(new Button { Text="Bộ lọc" },ShopTheme.KieuNut.Phu,"");
        nutLoc.Click+=(_,_)=>Chay(()=>
        {
            if(source==null)throw new InvalidOperationException("Hãy tải danh sách trước.");
            var status=tabs.Chon==0?null:tabs.TenChon;var rows=source.AsEnumerable().Where(r=>KhopNgoaiTab(r,false) && (status==null || r.Field<string>("TrangThai")==status)).ToList();
            using var dialog=new FrmLocDonHang(locDH,QuyTacBanHang.TrangThaiDon,l=>rows.Count(r=>KhopBoLoc(l,r)));
            if(dialog.ShowDialog(this)==DialogResult.OK) { locDH.GanTu(dialog.KetQua);BoLocDoi(); }
        });
        var lamMoi=ShopTheme.Nut(new Button { Text="Làm mới" },ShopTheme.KieuNut.Phu,"");
        lamMoi.Click+=(_,_)=>Chay(()=> { lists.Xoa();details.Xoa();Nap(); });

        var thanhLoc=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,WrapContents=true,BackColor=ShopTheme.Background,Padding=new Padding(0,S(18),0,S(14)) };
        foreach(Control c in new Control[]{tim,nutKhoang,nutKenh,nutLoc,lamMoi}) { c.Margin=new Padding(0,0,S(10),S(6));thanhLoc.Controls.Add(c); }
        // ô tìm kiếm giãn theo chỗ trống của hàng lọc (200–420px)
        thanhLoc.Resize+=(_,_)=>
        {
            int khac=new Control[]{nutKhoang,nutKenh,nutLoc,lamMoi}.Sum(c=>c.Width+c.Margin.Horizontal)+tim.Margin.Horizontal;
            tim.Width=Math.Clamp(thanhLoc.ClientSize.Width-khac-S(4),S(200),S(420));
        };

        dongLoc=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,Visible=false,WrapContents=true,BackColor=ShopTheme.Background,Padding=new Padding(0,0,0,S(10)) };

        var theBang=new TheTrang { Dock=DockStyle.Fill,Padding=new Padding(1,S(8),1,1) };
        grid=Sv4Ui.Luoi();
        grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;grid.ScrollBars=ScrollBars.Vertical;
        grid.ColumnHeadersDefaultCellStyle.BackColor=ShopTheme.Surface;grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=ShopTheme.Surface;
        grid.DataBindingComplete+=(_,_)=>DinhDangCot();
        grid.CellPainting+=VeO;grid.Resize+=(_,_)=>CotTheoBeRong();
        grid.MouseDown+=(_,_)=>khungNgay.Visible=false;
        var chan=new Panel { Dock=DockStyle.Bottom,Height=S(60),BackColor=ShopTheme.Surface,Padding=new Padding(S(24),0,S(16),0) };
        chan.Paint+=(_,e)=> { using var p=new Pen(ShopTheme.Line);e.Graphics.DrawLine(p,0,0,chan.Width,0); };
        hienThi=new Label { Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=ShopTheme.Muted,BackColor=ShopTheme.Surface,UseMnemonic=false };
        trang=new FlowLayoutPanel { Dock=DockStyle.Right,AutoSize=true,WrapContents=false,BackColor=ShopTheme.Surface,Padding=new Padding(0,S(11),0,0) };
        chan.Controls.Add(hienThi);chan.Controls.Add(trang);
        theBang.Controls.Add(grid);theBang.Controls.Add(chan);

        trai.Controls.Add(theBang);trai.Controls.Add(dongLoc);trai.Controls.Add(thanhLoc);trai.Controls.Add(tabs);

        // ---- cột phải: chi tiết đơn ----
        var phai=new TheTrang { Dock=DockStyle.Fill,Margin=Padding.Empty };
        XayChiTiet(phai);

        root.Controls.Add(trai,0,0);root.Controls.Add(phai,1,0);
        Controls.Add(root);Controls.Add(khungNgay);khungNgay.BringToFront();
        ShopTheme.Apply(this);
        grid.CurrentCellChanged+=(_,_)=> { if(!binding)ChiTiet(); };
        HienTrong("Chọn một đơn hàng ở danh sách bên trái để xem chi tiết.");
        FormClosed+=(_,_)=>hoanTim.Dispose();
    }

    // ---- khoảng ngày: nút hiển thị "dd/MM/yyyy – dd/MM/yyyy", bấm mở khung chọn hai ngày ----
    private void DatChuKhoang()=>nutKhoang.Text=$"{tu.Value:dd/MM/yyyy} – {den.Value:dd/MM/yyyy}";
    private Panel DungKhungNgay()
    {
        var p=new TheTrang { Visible=false,Padding=new Padding(S(16)),Size=new Size(S(330),S(176)) };
        var bang=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,BackColor=ShopTheme.Surface };
        bang.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));bang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        bang.Controls.Add(new Label { Text="Từ ngày",AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=ShopTheme.Muted },0,0);bang.Controls.Add(tu,1,0);
        bang.Controls.Add(new Label { Text="Đến ngày",AutoSize=true,Anchor=AnchorStyles.Left,ForeColor=ShopTheme.Muted },0,1);bang.Controls.Add(den,1,1);
        var apDung=ShopTheme.Nut(new Button { Text="Áp dụng",Anchor=AnchorStyles.Right },ShopTheme.KieuNut.Chinh);
        apDung.Click+=(_,_)=> { khungNgay.Visible=false;Chay(Nap); };
        bang.Controls.Add(apDung,1,2);
        p.Controls.Add(bang);return p;
    }
    private void MoKhungNgay()
    {
        if(khungNgay.Visible) { khungNgay.Visible=false;return; }
        var at=PointToClient(nutKhoang.PointToScreen(new Point(0,nutKhoang.Height+S(6))));
        khungNgay.Location=at;khungNgay.Visible=true;khungNgay.BringToFront();tu.Focus();
    }

    // ---- panel chi tiết ----
    private void XayChiTiet(TheTrang host)
    {
        var t=ShopTheme.Current;
        var noiDung=new Panel { Dock=DockStyle.Fill,BackColor=t.Surface,Margin=Padding.Empty };
        emptyState=new Label { Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=t.Muted,BackColor=t.Surface,Padding=new Padding(S(24)) };

        var hanhDong=new Panel { Dock=DockStyle.Bottom,Height=S(124),BackColor=t.Surface,Padding=new Padding(S(20),S(12),S(20),S(14)) };
        hanhDong.Paint+=(_,e)=> { using var p=new Pen(t.Line);e.Graphics.DrawLine(p,0,0,hanhDong.Width,0); };
        nutChinh=ShopTheme.Nut(new Button { Text="Xác nhận đơn",Dock=DockStyle.Top },ShopTheme.KieuNut.Chinh,"",new Size(S(300),S(40)));
        nutChinh.Click+=(_,_)=> { if(nutChinh.Tag is string moi)Chuyen(moi); };
        nutIn=ShopTheme.Nut(new Button { Text="In hóa đơn",Dock=DockStyle.Fill,Margin=new Padding(0,0,S(4),0) },ShopTheme.KieuNut.Phu,"",new Size(S(130),S(38)));
        nutIn.Click+=(_,_)=>Chay(Xuat);
        nutHuy=ShopTheme.Nut(new Button { Text="Hủy đơn",Dock=DockStyle.Fill,Margin=new Padding(S(4),0,0,0) },ShopTheme.KieuNut.Nguy,"",new Size(S(130),S(38)));
        nutHuy.Click+=(_,_)=>Chuyen("Đã hủy");
        var hai=new TableLayoutPanel { Dock=DockStyle.Bottom,Height=S(38),ColumnCount=2,BackColor=t.Surface,Margin=Padding.Empty };
        hai.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));hai.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        hai.Controls.Add(nutIn,0,0);hai.Controls.Add(nutHuy,1,0);
        hanhDong.Controls.Add(nutChinh);hanhDong.Controls.Add(hai);

        detailBody=new Panel { Dock=DockStyle.Fill,AutoScroll=true,Visible=false,BackColor=t.Surface };

        // khối đầu: mã đơn + huy hiệu, dòng thời gian/kênh, tiến trình
        dau=new Panel { Dock=DockStyle.Top,Height=S(132),BackColor=t.Surface,Padding=new Padding(S(20),S(14),S(20),S(4)) };
        maHd=new Label { AutoSize=false,Dock=DockStyle.Fill,Font=ShopTheme.Face("Segoe UI",13f,FontStyle.Bold),ForeColor=t.Ink,BackColor=t.Surface,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true };
        badge=new HuyHieu { Anchor=AnchorStyles.Right,Nho=true };
        var hang=new TableLayoutPanel { Dock=DockStyle.Top,Height=S(32),ColumnCount=2,BackColor=t.Surface,Margin=Padding.Empty };
        hang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));hang.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hang.Controls.Add(maHd,0,0);hang.Controls.Add(badge,1,0);
        meta=new Label { Dock=DockStyle.Top,Height=S(24),ForeColor=t.Muted,BackColor=t.Surface,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true,Font=ShopTheme.Face("Segoe UI",9f) };
        buoc=new BuocDon { Dock=DockStyle.Top };
        dau.Controls.Add(buoc);dau.Controls.Add(meta);dau.Controls.Add(hang);

        // khối sản phẩm
        var sp=new Panel { Dock=DockStyle.Top,AutoSize=true,BackColor=t.Surface,Padding=new Padding(S(20),S(8),S(20),S(10)) };
        sp.Paint+=(_,e)=> { using var p=new Pen(t.Line);e.Graphics.DrawLine(p,0,0,sp.Width,0); };
        spTieuDe=new Label { Dock=DockStyle.Left,AutoSize=true,Font=ShopTheme.Face("Segoe UI Semibold",9f),ForeColor=t.Muted,BackColor=t.Surface,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(0,S(6),0,0) };
        spSoMon=new Label { Dock=DockStyle.Right,AutoSize=true,ForeColor=t.Muted,BackColor=t.Surface,TextAlign=ContentAlignment.MiddleRight,Padding=new Padding(0,S(6),0,0) };
        var spDau=new Panel { Dock=DockStyle.Top,Height=S(32),BackColor=t.Surface };spDau.Controls.Add(spTieuDe);spDau.Controls.Add(spSoMon);
        cards=new FlowLayoutPanel { Dock=DockStyle.Top,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=false,BackColor=t.Surface,Height=S(46) };
        cards.SizeChanged+=(_,_)=>XepThe();
        xemTatCa=ShopTheme.Nut(new Button { Text="Xem tất cả sản phẩm",Dock=DockStyle.Top },ShopTheme.KieuNut.Nhat,null,new Size(S(300),S(34)));
        xemTatCa.Click+=(_,_)=> { moRong=!moRong;CapNhatDanhSach(); };
        var cach1=new Panel { Dock=DockStyle.Top,Height=S(8),BackColor=t.Surface };
        tomTat=new KhoiTien { Dock=DockStyle.Top };
        thongTin=new Label { Dock=DockStyle.Top,AutoSize=false,Height=0,Visible=false,ForeColor=t.Muted,BackColor=t.Surface,Padding=new Padding(0,S(4),0,0) };
        sp.Controls.Add(tomTat);sp.Controls.Add(cach1);sp.Controls.Add(thongTin);sp.Controls.Add(xemTatCa);sp.Controls.Add(cards);

        // khối khách hàng + lý do hủy
        khachKhoi=new Panel { Dock=DockStyle.Top,AutoSize=true,BackColor=t.Surface,Padding=new Padding(S(20),0,S(20),S(8)) };
        khachKhoi.Paint+=(_,e)=> { using var p=new Pen(t.Line);e.Graphics.DrawLine(p,0,0,khachKhoi.Width,0); };
        khach=new KhoiKhach { Dock=DockStyle.Top };
        lyDo=new Label { Dock=DockStyle.Top,AutoSize=true,ForeColor=t.Danger,BackColor=t.Surface,UseMnemonic=false,Padding=new Padding(0,S(4),0,S(6)) };
        khachKhoi.Controls.Add(lyDo);khachKhoi.Controls.Add(khach);
        khachKhoi.SizeChanged+=(_,_)=>lyDo.MaximumSize=new Size(Math.Max(100,khachKhoi.ClientSize.Width-khachKhoi.Padding.Horizontal),0);

        detailBody.Controls.Add(khachKhoi);detailBody.Controls.Add(sp);detailBody.Controls.Add(dau);
        noiDung.Controls.Add(detailBody);noiDung.Controls.Add(emptyState);noiDung.Controls.Add(hanhDong);
        host.Padding=new Padding(1,S(4),1,S(4));host.Controls.Add(noiDung);
    }

    // TV1: trạng thái trống của panel chi tiết (chưa chọn đơn / không có đơn).
    private void HienTrong(string text)
    {
        emptyState.Text=text;emptyState.Visible=true;detailBody.Visible=false;XoaThe();
        nutChinh.Visible=false;nutIn.Enabled=nutHuy.Enabled=false;
    }
    private void XoaThe()
    {
        cards.SuspendLayout();
        foreach(Control c in cards.Controls.Cast<Control>().ToArray()) { cards.Controls.Remove(c);c.Dispose(); }
        cards.ResumeLayout();chiTietHienTai=null;
    }
    // TV1: mỗi dòng chi tiết thành một dòng gọn; mặc định chỉ hiện 3 dòng đầu, nút "Xem tất cả" mở rộng / thu gọn ngay tại chỗ.
    private void DungThe(DataTable detail)
    {
        cards.SuspendLayout();XoaThe();chiTietHienTai=detail;moRong=false;
        foreach(DataRow row in detail.Rows)cards.Controls.Add(new TheSP(row));
        cards.ResumeLayout();CapNhatDanhSach();
        int soMon=detail.AsEnumerable().Sum(r=>Convert.ToInt32(r["SoLuong"]));
        spTieuDe.Text=$"SẢN PHẨM ({detail.Rows.Count})";spSoMon.Text=$"{soMon} món";
        if(grid.CurrentRow?.DataBoundItem is DataRowView v)
            tomTat.Dat(soMon,detail.AsEnumerable().Sum(r=>Convert.ToDecimal(r["ThanhTien"])),Convert.ToDecimal(v.Row["TienGiamGia"] is DBNull?0m:v.Row["TienGiamGia"]),Convert.ToDecimal(v.Row["TongTien"]));
    }
    // TV1: ẩn/hiện các dòng theo trạng thái thu gọn (3 dòng) hoặc mở rộng (tất cả), cập nhật chiều cao danh sách và chữ nút.
    private void CapNhatDanhSach()
    {
        int n=cards.Controls.Count,hien=moRong?n:Math.Min(n,3);
        cards.SuspendLayout();
        for(int i=0;i<n;i++) { var c=(TheSP)cards.Controls[i];c.Visible=i<hien;c.CoVachDuoi=i<hien-1;c.Invalidate(); }
        cards.Height=Math.Max(S(46),hien*S(46));cards.ResumeLayout();XepThe();
        xemTatCa.Visible=n>3;xemTatCa.Text=moRong?"Thu gọn  ▴":$"Xem tất cả {n} sản phẩm  ▾";
    }
    // TV1: dàn chiều rộng và chiều cao các dòng sản phẩm theo chiều rộng khung.
    private void XepThe()
    {
        if(cards.Controls.Count==0)return;
        cards.SuspendLayout();
        int w=Math.Max(120,cards.ClientSize.Width);
        foreach(Control c in cards.Controls) { c.Width=w;c.Height=S(46); }
        cards.ResumeLayout();
    }

    protected override void OnLoad(EventArgs e)
    { base.OnLoad(e);if(DesignMode || !QuyenForm.KiemTraKhiMo(this,Quyen))return;Chay(Nap); }
    private void Chay(Action a)=>Sv4Ui.Chay(this,Quyen,a);

    // ---- tải dữ liệu (CSDL, có bộ nhớ đệm) và lọc phía máy (tab, kênh, tìm kiếm, lọc nâng cao) ----
    private async void Nap()
    {
        var from=tu.Value.Date;var to=den.Value.Date;
        var scope=$"{DbHelper.ConnectionString}|{PhienDangNhap.MaTK}|{PhienDangNhap.VaiTro}|{DbHelper.DauHieuDuLieu}";
        await ShopTheme.Load(this,()=>lists.Lay((from,to),scope,()=>new HoaDonBUS().LayDanhSachHienThi(from,to)),rows=>
        {
            source=rows;capNhat=DateTime.Now;ApDungLoc(chiTiet:false);
            TieuDeDoi?.Invoke(this,EventArgs.Empty);
        },rows=>rows.Rows.Count==0);
        ChiTiet();
    }

    // TV1: số điều kiện trên nút, vẽ lại dòng chip và lọc lại khi bộ lọc đổi (từ cửa sổ hoặc bấm × trên chip)
    private void BoLocDoi()
    {
        nutLoc.Text=locDH.SoDieuKien==0?"Bộ lọc":$"Bộ lọc ({locDH.SoDieuKien})";
        ThanhDieuKien.Ve(dongLoc,locDH.CacDieuKien(t=>t.ToString("N0",ShopTheme.Vietnamese)+" đ"),BoLocDoi);
        trangHienTai=0;ApDungLoc();
    }
    private static bool KhopBoLoc(LocDonHang l,DataRow r)
        =>l.Khop(r.Field<DateTime>("NgayLap"),r.Field<string>("TrangThai")!,Convert.ToDecimal(r["TongTien"]),
            r.Table.Columns.Contains("DaThanhToan") && r["DaThanhToan"] is true,DateTime.Today);

    private bool KhopNgoaiTab(DataRow r)=>KhopNgoaiTab(r,true);
    private bool KhopNgoaiTab(DataRow r,bool coBoLoc)
    {
        var search=tim.Hop.Text.Trim();
        return (kenh==null || r.Field<string>("LoaiBan")==kenh) &&
            (search.Length==0 || new[]{"MaHD","KhachHang","SDT","Email"}.Any(c=>Convert.ToString(r[c])!.Contains(search.TrimStart('#'),StringComparison.CurrentCultureIgnoreCase))) &&
            (!coBoLoc || KhopBoLoc(locDH,r));
    }

    private void ApDungLoc(bool chiTiet=true)
    {
        if(source==null)return;
        var hop=source.AsEnumerable().Where(KhopNgoaiTab).ToList();
        tabs.DatSo("Tất cả",hop.Count);
        foreach(var st in QuyTacBanHang.TrangThaiDon)tabs.DatSo(st,hop.Count(r=>r.Field<string>("TrangThai")==st));
        var status=tabs.Chon==0?null:tabs.TenChon;
        var loc=hop.Where(r=>status==null || r.Field<string>("TrangThai")==status).ToList();
        soDonLoc=loc.Count;
        int soTrang=Math.Max(1,(loc.Count+CoTrang-1)/CoTrang);trangHienTai=Math.Clamp(trangHienTai,0,soTrang-1);
        var filtered=source.Clone();
        foreach(var row in loc.Skip(trangHienTai*CoTrang).Take(CoTrang))filtered.ImportRow(row);
        filtered.ExtendedProperties["HoTroLyDoHuy"]=source.ExtendedProperties["HoTroLyDoHuy"];
        binding=true;try { grid.DataSource=filtered; }finally { binding=false; }
        int dau=loc.Count==0?0:trangHienTai*CoTrang+1,cuoi=Math.Min(loc.Count,(trangHienTai+1)*CoTrang);
        hienThi.Text=loc.Count==0?"Không có đơn phù hợp":$"Hiển thị {dau}–{cuoi} trên {loc.Count} đơn";
        DungPhanTrang(soTrang);
        if(chiTiet)ChiTiet();
    }

    private void DungPhanTrang(int soTrang)
    {
        trang.SuspendLayout();
        foreach(Control c in trang.Controls.Cast<Control>().ToArray()) { trang.Controls.Remove(c);c.Dispose(); }
        var co=new Size(S(38),S(38));
        Button Nut(string text,int toi,bool chon=false,bool bat=true)
        {
            var b=ShopTheme.Nut(new Button { Text=text,Margin=new Padding(S(4),0,0,0),Enabled=bat,AccessibleName=text.Length==1&&!char.IsDigit(text[0])?(toi<trangHienTai?"Trang trước":"Trang sau"):$"Trang {text}" },
                chon?ShopTheme.KieuNut.Nhat:text.All(char.IsDigit)?ShopTheme.KieuNut.Chu:ShopTheme.KieuNut.Phu,null,co);
            b.Click+=(_,_)=> { trangHienTai=toi;ApDungLoc(); };return b;
        }
        trang.Controls.Add(Nut("‹",trangHienTai-1,bat:trangHienTai>0));
        // tối đa 5 số trang quanh trang hiện tại
        int a=Math.Max(0,Math.Min(trangHienTai-2,soTrang-5)),b=Math.Min(soTrang,a+5);
        for(int i=a;i<b;i++)trang.Controls.Add(Nut((i+1).ToString(),i,i==trangHienTai));
        trang.Controls.Add(Nut("›",trangHienTai+1,bat:trangHienTai<soTrang-1));
        trang.ResumeLayout();
    }

    // TV1: lưới chỉ hiện 6 cột như bản thiết kế; các cột còn lại vẫn có trong dữ liệu (chi tiết, bộ kiểm tra dùng)
    private void DinhDangCot()
    {
        var hien=new Dictionary<string,(string Ten,int TrongSo)> { ["MaHD"]=("Mã đơn",80),["KhachHang"]=("Khách hàng",170),["NgayLap"]=("Ngày lập",100),
            ["LoaiBan"]=("Kênh / TT",115),["TongTien"]=("Tổng tiền",120),["TrangThai"]=("Trạng thái",140) };
        foreach(DataGridViewColumn c in grid.Columns)
        {
            if(!hien.TryGetValue(c.Name,out var h)) { c.Visible=false;continue; }
            c.HeaderText=h.Ten;c.FillWeight=h.TrongSo;c.HeaderCell.Style.WrapMode=DataGridViewTriState.False;c.MinimumWidth=c.Name=="KhachHang"?S(120):S(h.TrongSo*9/10);c.SortMode=DataGridViewColumnSortMode.NotSortable;
            c.HeaderCell.Style.Alignment=c.Name=="TongTien"?DataGridViewContentAlignment.MiddleRight:DataGridViewContentAlignment.MiddleLeft;
        }
        CotTheoBeRong();
        grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;
        foreach(DataGridViewRow r in grid.Rows)r.Height=S(68);
        grid.RowTemplate.Height=S(68);
    }

    // Lưới hẹp (màn hình nhỏ): ẩn cột Kênh / TT, thông tin này vẫn hiện ở panel chi tiết
    private void CotTheoBeRong()
    {
        if(grid.Columns.Contains("LoaiBan"))grid.Columns["LoaiBan"]!.Visible=grid.ClientSize.Width>=S(720);
    }

    // TV1: vẽ ô theo bản thiết kế: "#24" đậm navy, tên + SĐT, ngày + giờ, kênh + hình thức TT, tổng tiền + phần giảm
    private void VeO(object? sender,DataGridViewCellPaintingEventArgs e)
    {
        if(e.RowIndex<0 || e.ColumnIndex<0 || e.Graphics==null)return;
        var col=grid.Columns[e.ColumnIndex].Name;
        if(col is not ("MaHD" or "KhachHang" or "NgayLap" or "LoaiBan" or "TongTien"))return;
        if(grid.Rows[e.RowIndex].DataBoundItem is not DataRowView v)return;
        var r=v.Row;var t=ShopTheme.Current;bool sel=(e.State&DataGridViewElementStates.Selected)!=0;
        e.PaintBackground(e.CellBounds,sel);
        var thuong=ShopTheme.Face("Segoe UI",10.5f);var dam=ShopTheme.Face("Segoe UI Semibold",10.5f);
        switch(col)
        {
            case "MaHD":
                if(sel) { using var b=new SolidBrush(t.Accent);e.Graphics.FillRectangle(b,e.CellBounds.X,e.CellBounds.Y,S(3),e.CellBounds.Height); }
                VeChung.HaiDong(e,$"#{r["MaHD"]}",null,dam,t.Accent);break;
            case "KhachHang":
                VeChung.HaiDong(e,Convert.ToString(r["KhachHang"])??"",r["SDT"] is DBNull or null?"—":Convert.ToString(r["SDT"]),thuong,t.Ink);break;
            case "NgayLap":
                var d=r.Field<DateTime>("NgayLap");VeChung.HaiDong(e,d.ToString("dd/MM/yyyy"),d.ToString("HH:mm"),thuong,t.Ink);break;
            case "LoaiBan":
                var loaiBan=Convert.ToString(r["LoaiBan"])??"";
                VeChung.HaiDong(e,loaiBan,Convert.ToString(r["HinhThucTT"]),thuong,t.Ink,icon:loaiBan=="Online"?"":"");break;
            case "TongTien":
                decimal giam=r["TienGiamGia"] is DBNull?0:Convert.ToDecimal(r["TienGiamGia"]);
                VeChung.HaiDong(e,DinhDang.Tien(r["TongTien"]),giam>0?"−"+DinhDang.Tien(giam):null,dam,t.Ink,Color.FromArgb(21,128,61),phai:true);break;
        }
        e.Handled=true;
    }

    private int Ma()=>Sv4Ui.MaDong(grid,"MaHD")??throw new ArgumentException("Hãy chọn một hóa đơn.");

    // Bước kế tiếp của đơn online và chữ trên nút chính
    private static (string Moi,string Chu)? BuocKe(string status)=>status switch
    {
        "Chờ xác nhận"=>("Đã xác nhận","Xác nhận đơn"),"Đã xác nhận"=>("Đang giao","Giao hàng"),"Đang giao"=>("Hoàn thành","Hoàn thành đơn"),_=>null
    };

    private async void ChiTiet()
    {
        if(IsDisposed || Disposing)return;
        if(InvokeRequired) { ShopTheme.OnUi(this,ChiTiet);return; }
        var version=++detailVersion;
        bool supported=grid.DataSource is DataTable src && src.ExtendedProperties["HoTroLyDoHuy"] is true;
        const string noSupport="CSDL chưa hỗ trợ cập nhật trạng thái SV4; hiện chỉ xem / xuất đơn.";
        if(Sv4Ui.MaDong(grid,"MaHD") is not int ma) { HienTrong("Không có đơn hàng trong khoảng lọc."+(!supported?"\n"+noSupport:""));return; }
        var r=((DataRowView)grid.CurrentRow!.DataBoundItem).Row;
        string status=Convert.ToString(r["TrangThai"])??"";bool online=Convert.ToString(r["LoaiBan"])=="Online";
        string Or(object? v){ var s=Convert.ToString(v);return string.IsNullOrWhiteSpace(s)?"—":s; }
        emptyState.Visible=false;detailBody.Visible=true;
        maHd.Text=$"Đơn hàng #{ma}";badge.Text=status;
        var ngay=r.Field<DateTime>("NgayLap");
        var httt=Convert.ToString(r["HinhThucTT"])??"";
        bool daTra=r.Table.Columns.Contains("DaThanhToan") && r["DaThanhToan"] is true;
        var phu=new List<string>{ngay.ToString("dd/MM/yyyy"),ngay.ToString("HH:mm")};
        if(!online)phu.Add(Convert.ToString(r["LoaiBan"])??"");
        if(httt.Length>0)phu.Add(httt);
        if(status!="Đã hủy" && (daTra || online))phu.Add(daTra?"Đã thanh toán":"Chưa thanh toán");
        meta.Text=string.Join(" · ",phu.Where(x=>x.Length>0));
        buoc.TrangThai=status;buoc.Visible=online && status!="Đã hủy";dau.Height=S(buoc.Visible?132:76);
        var lienHe=string.Join(" · ",new[]{Convert.ToString(r["SDT"]),Convert.ToString(r["Email"])}.Where(x=>!string.IsNullOrWhiteSpace(x)));
        khach.Dat(r["SDT"] is DBNull && Convert.ToString(r["KhachHang"])=="Khách vãng lai"?"Khách lẻ":Or(r["KhachHang"]),lienHe.Length==0?"Không có thông tin liên hệ":lienHe,Or(r["DiaChiKhachHang"]));
        lyDo.Text=status=="Đã hủy"?"Lý do hủy: "+Or(r["LyDoHuy"]):"";lyDo.Visible=lyDo.Text.Length>0;
        var ke=BuocKe(status);
        nutChinh.Visible=supported && online && ke!=null && QuyTacBanHang.DuocChuyen(status,ke.Value.Moi);
        if(ke is var (moi,chu)) { nutChinh.Text=chu;nutChinh.Tag=moi; }
        nutIn.Enabled=true;nutHuy.Enabled=supported && online && QuyTacBanHang.DuocChuyen(status,"Đã hủy");
        tomTat.Dat(0,0,r["TienGiamGia"] is DBNull?0m:Convert.ToDecimal(r["TienGiamGia"]),Convert.ToDecimal(r["TongTien"]));
        XoaThe();spTieuDe.Text="SẢN PHẨM";spSoMon.Text="";xemTatCa.Visible=false;moRong=false;ThongBao("Đang tải chi tiết…");
        var scope=$"{DbHelper.ConnectionString}|{PhienDangNhap.MaTK}|{PhienDangNhap.VaiTro}|{DbHelper.DauHieuDuLieu}";
        try
        {
            var detail=await Task.Run(()=>details.Lay(ma,scope,()=>new HoaDonBUS().LayChiTietHienThi(ma)));
            if(IsDisposed || version!=detailVersion)return;
            DungThe(detail);ThongBao(supported?"":noSupport);
        }
        catch(Exception ex) { if(!IsDisposed && version==detailVersion)ThongBao(LoiCsdl.ThongBao(ex)); }
    }
    // TV1: dòng thông báo nhỏ trong panel chi tiết (đang tải / lỗi / CSDL chưa hỗ trợ); rỗng thì ẩn.
    private void ThongBao(string text)
    {
        thongTin.Text=text;thongTin.Visible=text.Length>0;
        thongTin.Height=text.Length==0?0:TextRenderer.MeasureText(text,thongTin.Font,new Size(Math.Max(120,thongTin.Width),0),TextFormatFlags.WordBreak).Height+S(10);
    }
    // SV4: truyền trạng thái đang thấy, không đọc lại rồi ghi đè yêu cầu từ máy khác.
    private void Chuyen(string moi)=>Chay(()=>
    {
        if(grid.DataSource is DataTable table && table.ExtendedProperties["HoTroLyDoHuy"] is false)
            throw new InvalidOperationException("CSDL thiếu trường lý do hủy theo bản SV4. Chỉ xem/xuất đơn; liên hệ quản trị viên trước khi cập nhật trạng thái.");
        int ma=Ma();string cu=(string)grid.CurrentRow!.Cells["TrangThai"].Value;
        HoaDonBUS.KiemTraChuyen(cu,moi);
        string? lyDo=null;
        if(moi=="Đã hủy") { lyDo=Sv4Ui.NhapLyDo(this);if(lyDo==null)return;HoaDonBUS.KiemTraLyDoHuy(lyDo); }
        if(!Sv4Ui.XacNhan(this,$"Chuyển đơn {ma}: {cu} → {moi}?"))return;
        GhiTrangThai(ma,cu,moi,lyDo);
    });
    private async void GhiTrangThai(int ma,string cu,string moi,string? lyDo)
    {
        var success=await ShopTheme.Load(this,()=> { new HoaDonBUS().ChuyenTrangThai(ma,cu,moi,lyDo);return true; },_=>{});
        if(success)Nap();
    }
    private void Xuat()
    {
        int ma=Ma();using var d=new SaveFileDialog { Filter="PDF|*.pdf",FileName=$"HoaDon_{ma}.pdf" };
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        GhiPdf(d.FileName,ma);
    }
    private async void GhiPdf(string path,int ma)
    {
        var success=await ShopTheme.Load(this,()=> { var bus=new HoaDonBUS();var hd=bus.LayTheoMa(ma)??throw new InvalidOperationException("Không tìm thấy hóa đơn.");XuatTaiLieu.HoaDonPdf(path,hd,bus.LayChiTietHienThi(ma));return true; },_=>{});
        if(success)MessageBox.Show(this,"Đã xuất hóa đơn PDF.");
    }
}
