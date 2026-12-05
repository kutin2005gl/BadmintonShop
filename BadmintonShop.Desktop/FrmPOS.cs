using System.ComponentModel;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

public class DongPOS
{
    public int MaSP { get; set; }
    public string TenSP { get; set; }="";
    public int SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal GiamGia { get; set; }
    public decimal ThanhTien { get; set; }
}

// TV1: màn Bán tại quầy theo bản thiết kế Figma: lưới thẻ sản phẩm + chip danh mục bên trái, giỏ hàng và thanh toán tiền mặt bên phải.
// Nghiệp vụ giữ nguyên bản SV4: báo giá khuyến mãi từ GioHangService, mã yêu cầu chống bán trùng, giá thay đổi thì báo lại.
public class FrmPOS : Form, IUnsavedWork
{
    private DataGridView gioLuoi=null!;
    private OTimKiem tim=null!;private TextBox voucher=null!;private NumericUpDown tien=null!;
    private Label tongTien=null!,tamTinh=null!,giamSP=null!,giamHD=null!,nhanGiamHD=null!,tienThua=null!,nhanTienThua=null!,ketQua=null!,voucherInfo=null!,soSP=null!;
    private Panel infoVoucher=null!;private FlowLayoutPanel chips=null!,the=null!,goiY=null!;private Button luu=null!,boMa=null!,apDung=null!;
    private readonly BindingList<DongPOS> gio=new();
    private List<ThePOS> tatCaThe=new();private string? danhMucChon;
    private readonly System.Windows.Forms.Timer hoanTim=new() { Interval=200 };
    private Guid yeuCau=Guid.NewGuid();
    private bool hoTroPOS,dangLuu,binding;
    private int? maDaLuu;
    private string? voucherYeuCau;
    private KetQuaGioHang? baoGia;
    private const ChucNang Quyen=ChucNang.DonHangPOS;
    public bool HasUnsavedWork=>gio.Count>0 || tien.Value>0 || !string.IsNullOrWhiteSpace(voucher.Text);
    public FrmPOS() { InitializeComponent(); }
    private int S(int v)=>LogicalToDeviceUnits(v);

    private void InitializeComponent()
    {
        Text="Bán tại quầy";Size=new Size(1200,820);MinimumSize=new Size(900,540);AutoScaleMode=AutoScaleMode.Font;
        BackColor=ShopTheme.Background;Padding=new Padding(S(32),0,S(28),S(12));
        var t=ShopTheme.Current;

        var root=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=t.Bg,Margin=Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,S(400)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        root.Resize+=(_,_)=>root.ColumnStyles[1].Width=Math.Clamp(root.Width*36/100,S(340),S(440));

        // ---- trái: tìm kiếm, chip danh mục, lưới thẻ ----
        var trai=new Panel { Dock=DockStyle.Fill,BackColor=t.Bg,Margin=new Padding(0,0,S(20),0) };
        tim=new OTimKiem("Tìm tên, mã sản phẩm hoặc thương hiệu…") { Dock=DockStyle.Fill,Margin=Padding.Empty };
        tim.Hop.TextChanged+=(_,_)=> { hoanTim.Stop();hoanTim.Start(); };
        tim.Hop.KeyDown+=(_,e)=> { if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;ThemTheDauTien(); } };
        hoanTim.Tick+=(_,_)=> { hoanTim.Stop();LocThe(); };
        var lamMoi=ShopTheme.Nut(new Button { Text="",AccessibleName="Tải lại sản phẩm và giá",Dock=DockStyle.Right },ShopTheme.KieuNut.Phu,"",new Size(S(44),S(42)));
        lamMoi.Click+=(_,_)=>Chay(Nap);
        var hangTim=new Panel { Dock=DockStyle.Top,Height=S(42),BackColor=t.Bg };
        hangTim.Controls.Add(tim);hangTim.Controls.Add(new Panel { Dock=DockStyle.Right,Width=S(10),BackColor=t.Bg });hangTim.Controls.Add(lamMoi);
        chips=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,WrapContents=true,BackColor=t.Bg,Padding=new Padding(0,S(16),0,S(10)) };
        the=new FlowLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true,BackColor=t.Bg,Padding=new Padding(0,S(4),0,S(8)) };
        the.Resize+=(_,_)=>XepThe();
        ketQua=new Label { Dock=DockStyle.Bottom,AutoSize=false,Height=S(30),ForeColor=t.Muted,BackColor=t.Bg,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false };
        trai.Controls.Add(the);trai.Controls.Add(ketQua);trai.Controls.Add(chips);trai.Controls.Add(hangTim);

        // ---- phải: giỏ hàng (cuộn khi màn hình thấp) ----
        var theGio=new TheTrang { Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(1,S(6),1,S(6)) };
        var cuon=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=t.Surface,Padding=new Padding(S(22),S(14),S(22),S(14)) };

        var dau=new Panel { Dock=DockStyle.Top,Height=S(44),BackColor=t.Surface };
        var tieuDe=new Label { Text="Giỏ hàng",AutoSize=true,Font=ShopTheme.Face("Segoe UI",15f,FontStyle.Bold),ForeColor=t.Ink,BackColor=t.Surface,Location=new Point(0,S(4)) };
        soSP=new Label { AutoSize=true,Font=ShopTheme.Face("Segoe UI Semibold",9.5f),ForeColor=t.Accent,BackColor=t.AccentSoft,Padding=new Padding(S(8),S(3),S(8),S(3)),Location=new Point(S(118),S(10)) };
        var gioMoi=ShopTheme.Nut(new Button { Text="Giỏ mới",Anchor=AnchorStyles.Top|AnchorStyles.Right },ShopTheme.KieuNut.Chu,"");
        gioMoi.Click+=(_,_)=>Chay(Moi);
        dau.Controls.Add(tieuDe);dau.Controls.Add(soSP);dau.Controls.Add(gioMoi);
        dau.Resize+=(_,_)=>gioMoi.Location=new Point(dau.Width-gioMoi.Width,0);
        tieuDe.SizeChanged+=(_,_)=>soSP.Left=tieuDe.Right+S(10);

        var khach=new Panel { Dock=DockStyle.Top,Height=S(62),BackColor=t.Surface,Padding=new Padding(0,S(8),0,S(4)) };
        khach.Paint+=(_,e)=>
        {
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;var r=new Rectangle(0,S(6),khach.Width-1,khach.Height-S(10));
            using(var p=ShopTheme.BoGoc(r,S(10)))using(var b=new SolidBrush(t.SurfaceAlt))g.FillPath(b,p);
            TextRenderer.DrawText(g,"",ShopTheme.IconFace(13f),new Rectangle(S(14),r.Y,S(24),r.Height),t.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            var f1=ShopTheme.Face("Segoe UI Semibold",10.5f);var f2=ShopTheme.Face("Segoe UI",9f);int y=r.Y+(r.Height-LuoiTrang.CaoChu(g, f1)-LuoiTrang.CaoChu(g, f2))/2;
            TextRenderer.DrawText(g,"Khách lẻ",f1,new Point(S(48),y),t.Ink,TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g,"Hóa đơn tại quầy không gắn hồ sơ khách",f2,new Rectangle(S(48),y+LuoiTrang.CaoChu(g, f1),r.Width-S(56),LuoiTrang.CaoChu(g, f2)),t.Muted,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
        };

        gioLuoi=new DataGridView { Dock=DockStyle.Top,ReadOnly=true,AutoGenerateColumns=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,ColumnHeadersVisible=false,
            SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ScrollBars=ScrollBars.Vertical,AccessibleName="Giỏ hàng" };
        ShopTheme.StyleGrid(gioLuoi);
        gioLuoi.CellBorderStyle=DataGridViewCellBorderStyle.None;gioLuoi.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;gioLuoi.RowTemplate.Height=VeGioPOS.Cao(this);
        gioLuoi.DefaultCellStyle.SelectionBackColor=t.Surface;gioLuoi.DefaultCellStyle.SelectionForeColor=t.Ink;
        gioLuoi.DataSource=gio;
        void CartColumns()
        {
            foreach(DataGridViewColumn column in gioLuoi.Columns)column.Visible=column.Name=="TenSP";
            foreach(DataGridViewRow r in gioLuoi.Rows)r.Height=VeGioPOS.Cao(this);
            gioLuoi.Height=Math.Clamp(gio.Count,1,4)*VeGioPOS.Cao(this)+2;
        }
        gioLuoi.DataBindingComplete+=(_,_)=>CartColumns();CartColumns();
        gioLuoi.CellPainting+=(_,e)=>
        {
            if(e.RowIndex<0 || e.Graphics==null || gioLuoi.Rows[e.RowIndex].DataBoundItem is not DongPOS d)return;
            e.PaintBackground(e.CellBounds,false);VeGioPOS.Ve(gioLuoi,e.Graphics,e.CellBounds,d);e.Handled=true;
        };
        gioLuoi.CellMouseClick+=(_,e)=>
        {
            if(e.RowIndex<0 || gioLuoi.Rows[e.RowIndex].DataBoundItem is not DongPOS d)return;
            var cell=gioLuoi.GetCellDisplayRectangle(e.ColumnIndex,e.RowIndex,false);var (tru,cong)=VeGioPOS.VungNut(gioLuoi,cell);
            var p=new Point(cell.X+e.X,cell.Y+e.Y);
            if(tru.Contains(p))Chay(()=>DoiSoLuong(d,d.SoLuong-1));else if(cong.Contains(p))Chay(()=>DoiSoLuong(d,d.SoLuong+1));
        };
        gioLuoi.KeyDown+=(_,e)=>
        {
            if(gioLuoi.CurrentRow?.DataBoundItem is not DongPOS d)return;
            if(e.KeyCode==Keys.Delete) { Chay(Bo);e.Handled=true; }
            else if(e.KeyCode is Keys.Add or Keys.Oemplus) { Chay(()=>DoiSoLuong(d,d.SoLuong+1));e.Handled=true; }
            else if(e.KeyCode is Keys.Subtract or Keys.OemMinus) { Chay(()=>DoiSoLuong(d,d.SoLuong-1));e.Handled=true; }
        };
        var gioTrong=new Label { Dock=DockStyle.Fill,Text="Giỏ trống — bấm vào thẻ sản phẩm để thêm",TextAlign=ContentAlignment.MiddleCenter,ForeColor=t.Muted,BackColor=t.Surface };
        gioLuoi.Controls.Add(gioTrong);gio.ListChanged+=(_,_)=>gioTrong.Visible=gio.Count==0;

        // voucher
        voucher=new TextBox { MaxLength=30,PlaceholderText="Nhập mã voucher",AccessibleName="Mã voucher" };
        var oVoucher=new OTimKiem("Nhập mã voucher","") { Dock=DockStyle.Fill,Margin=Padding.Empty };
        // dùng chính ô nhập của OTimKiem làm ô voucher (giữ AccessibleName cho bộ kiểm tra)
        oVoucher.Controls.Remove(oVoucher.Hop);voucher.BorderStyle=BorderStyle.None;voucher.Font=ShopTheme.Face("Segoe UI",10.5f);
        oVoucher.Controls.Add(voucher);oVoucher.Layout+=(_,_)=>voucher.SetBounds(S(38),(oVoucher.Height-voucher.PreferredHeight)/2,Math.Max(10,oVoucher.Width-S(48)),voucher.PreferredHeight);
        apDung=ShopTheme.Nut(new Button { Text="Áp dụng",Dock=DockStyle.Right },ShopTheme.KieuNut.Nhat);
        apDung.Click+=(_,_)=>Chay(()=> { voucherYeuCau=MaVoucher();TinhLai(); });
        boMa=ShopTheme.Nut(new Button { Text="Bỏ mã",Dock=DockStyle.Right,Visible=false },ShopTheme.KieuNut.Chu);
        boMa.Click+=(_,_)=> { voucherYeuCau=null;voucher.Clear();TinhLai(); };
        var hangVoucher=new Panel { Dock=DockStyle.Top,Height=S(44),BackColor=t.Surface,Margin=Padding.Empty };
        hangVoucher.Controls.Add(oVoucher);hangVoucher.Controls.Add(new Panel { Dock=DockStyle.Right,Width=S(8),BackColor=t.Surface });hangVoucher.Controls.Add(apDung);hangVoucher.Controls.Add(boMa);
        voucherInfo=new Label { Dock=DockStyle.Fill,AutoSize=false,ForeColor=Color.FromArgb(21,128,61),BackColor=Color.FromArgb(232,247,238),TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(S(30),0,S(8),0),UseMnemonic=false };
        voucherInfo.Paint+=(_,e)=>TextRenderer.DrawText(e.Graphics,voucherInfo.ForeColor==ShopTheme.Danger?"":"",ShopTheme.IconFace(10f),new Rectangle(S(10),0,S(18),voucherInfo.Height),voucherInfo.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        infoVoucher=new Panel { Dock=DockStyle.Top,Height=S(40),BackColor=t.Surface,Padding=new Padding(0,S(8),0,0) };infoVoucher.Controls.Add(voucherInfo);
        voucherInfo.TextChanged+=(_,_)=>
        {
            voucherInfo.BackColor=voucherInfo.ForeColor==ShopTheme.Danger?t.DangerBg:Color.FromArgb(232,247,238);
            int h=TextRenderer.MeasureText(voucherInfo.Text,voucherInfo.Font,new Size(Math.Max(100,voucherInfo.Width-voucherInfo.Padding.Horizontal),0),TextFormatFlags.WordBreak).Height;
            infoVoucher.Height=Math.Max(S(40),h+S(20));
        };

        // tổng tiền
        var khoiTong=new TableLayoutPanel { Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,BackColor=t.SurfaceAlt,Padding=new Padding(S(16),S(12),S(16),S(10)),Margin=Padding.Empty };
        khoiTong.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));khoiTong.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Label Nhan(string s)=>new() { Text=s,AutoSize=true,ForeColor=t.Muted,BackColor=t.SurfaceAlt,Margin=new Padding(0,S(3),S(8),S(3)),UseMnemonic=false };
        Label GiaTri(string ten)=>new() { AutoSize=true,ForeColor=t.Ink,BackColor=t.SurfaceAlt,Margin=new Padding(0,S(3),0,S(3)),AccessibleName=ten,Anchor=AnchorStyles.Right,UseMnemonic=false };
        tamTinh=GiaTri("Tạm tính");giamSP=GiaTri("Giảm theo sản phẩm");giamHD=GiaTri("Voucher / ưu đãi hóa đơn");nhanGiamHD=Nhan("Voucher / ưu đãi hóa đơn");
        nhanGiamHD.MaximumSize=new Size(S(220),0);
        tongTien=new Label { AutoSize=true,Font=ShopTheme.Face("Segoe UI",17f,FontStyle.Bold),ForeColor=t.Accent,BackColor=t.SurfaceAlt,AccessibleName="Tổng thanh toán",Anchor=AnchorStyles.Right,Margin=new Padding(0,S(8),0,0) };
        var nhanTong=new Label { Text="Tổng thanh toán",AutoSize=true,Font=ShopTheme.Face("Segoe UI Semibold",10.5f),ForeColor=t.Ink,BackColor=t.SurfaceAlt,Anchor=AnchorStyles.Left,Margin=new Padding(0,S(10),0,0) };
        var vach=new Panel { Height=1,Dock=DockStyle.Fill,BackColor=t.Line,Margin=new Padding(0,S(6),0,0) };
        khoiTong.Controls.Add(Nhan("Tạm tính"),0,0);khoiTong.Controls.Add(tamTinh,1,0);
        khoiTong.Controls.Add(Nhan("Giảm theo sản phẩm"),0,1);khoiTong.Controls.Add(giamSP,1,1);
        khoiTong.Controls.Add(nhanGiamHD,0,2);khoiTong.Controls.Add(giamHD,1,2);
        khoiTong.Controls.Add(vach,0,3);khoiTong.SetColumnSpan(vach,2);
        khoiTong.Controls.Add(nhanTong,0,4);khoiTong.Controls.Add(tongTien,1,4);
        var boTong=new TheTrang { Dock=DockStyle.Top,BanKinh=10,Padding=new Padding(S(2)),Height=S(160) };
        boTong.Controls.Add(khoiTong);khoiTong.SizeChanged+=(_,_)=>boTong.Height=khoiTong.Height+S(4);
        boTong.Paint+=(_,_)=> { };

        // tiền khách đưa
        var nhanDua=new Label { Dock=DockStyle.Top,Text="Khách đưa",Height=S(34),TextAlign=ContentAlignment.BottomLeft,ForeColor=t.Ink,BackColor=t.Surface };
        tien=new NumericUpDown { Maximum=999999999999999999m,ThousandsSeparator=true,BorderStyle=BorderStyle.None,Font=ShopTheme.Face("Segoe UI",12f),AccessibleName="Tiền khách đưa",Width=S(200) };
        var oTien=new KhungO() { Dock=DockStyle.Top,AutoSize=false,Height=S(46),Padding=new Padding(S(12),S(10),S(12),S(4)) };oTien.Controls.Add(tien);
        oTien.Resize+=(_,_)=>tien.Width=Math.Max(S(80),oTien.ClientSize.Width-oTien.Padding.Horizontal-S(30));
        var donVi=new Label { Text="đ",AutoSize=true,ForeColor=t.Muted,BackColor=t.Surface,Margin=new Padding(S(4),S(2),0,0) };oTien.Controls.Add(donVi);
        goiY=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,WrapContents=true,BackColor=t.Surface,Padding=new Padding(0,S(8),0,0) };
        var hangThua=new Panel { Dock=DockStyle.Top,Height=S(46),BackColor=t.Surface };
        nhanTienThua=new Label { Dock=DockStyle.Left,AutoSize=true,Text="Tiền thừa trả khách",ForeColor=t.Muted,BackColor=t.Surface,Padding=new Padding(0,S(14),0,0),Font=ShopTheme.Face("Segoe UI",10.5f) };
        tienThua=new Label { Dock=DockStyle.Right,AutoSize=true,Font=ShopTheme.Face("Segoe UI",15f,FontStyle.Bold),ForeColor=Color.FromArgb(21,128,61),BackColor=t.Surface,Padding=new Padding(0,S(8),0,0),AccessibleName="Tiền thừa" };
        hangThua.Controls.Add(nhanTienThua);hangThua.Controls.Add(tienThua);

        luu=ShopTheme.Nut(new Button { Text="Thanh toán tiền mặt",Dock=DockStyle.Top },ShopTheme.KieuNut.Chinh,"",new Size(S(300),S(52)));
        luu.Font=ShopTheme.Face("Segoe UI Semibold",11f);luu.Click+=(_,_)=>Chay(ThanhToan);
        var inLai=new LinkLabel { Text="In lại hóa đơn gần nhất",Dock=DockStyle.Top,Height=S(40),TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline,
            LinkColor=t.Accent,ActiveLinkColor=t.Accent,BackColor=t.Surface,Font=ShopTheme.Face("Segoe UI Semibold",10f) };
        inLai.LinkClicked+=(_,_)=>Chay(Xuat);

        Control Cach(int h)=>new Panel { Dock=DockStyle.Top,Height=S(h),BackColor=t.Surface };
        var vachGio=new Panel { Dock=DockStyle.Top,Height=1,BackColor=t.Line };
        // Dock=Top: thêm theo thứ tự ngược (cái thêm sau nằm trên)
        foreach(var c in new Control[]{dau,khach,Cach(6),vachGio,gioLuoi,Cach(14),hangVoucher,infoVoucher,Cach(12),boTong,nhanDua,Cach(6),oTien,goiY,hangThua,Cach(6),luu,inLai}.Reverse())cuon.Controls.Add(c);
        theGio.Controls.Add(cuon);

        root.Controls.Add(trai,0,0);root.Controls.Add(theGio,1,0);
        Controls.Add(root);ShopTheme.Apply(this);
        FormClosing+=(_,e)=> { if(ShopTheme.IsBusy(this))e.Cancel=true;else if(HasUnsavedWork && !Sv4Ui.XacNhan(this,"Giỏ chưa thanh toán. Bỏ giỏ và đóng?"))e.Cancel=true; };
        FormClosed+=(_,_)=> { hoanTim.Dispose();XoaAnh(); };
        tien.ValueChanged+=(_,_)=>HienTong();voucher.TextChanged+=(_,_)=>HienTong();
        gio.ListChanged+=(_,_)=> { if(!binding)TinhLai();CapNhatTheTrongGio(); };HienTong();
    }

    protected override void OnLoad(EventArgs e)
    { base.OnLoad(e);if(DesignMode || !QuyenForm.KiemTraKhiMo(this,Quyen))return;Chay(Nap); }
    private void Chay(Action a)=>Sv4Ui.Chay(this,Quyen,a);
    private string? MaVoucher()=>string.IsNullOrWhiteSpace(voucher.Text)?null:voucher.Text.Trim().ToUpperInvariant();

    private sealed record DuLieuPOS(List<SanPham> Rows,bool Ready,Dictionary<int,string> DanhMuc,Dictionary<int,decimal> Giam,Dictionary<int,Image> Anh);

    private async void Nap()
    {
        if(IsDisposed || Disposing)return;
        if(InvokeRequired) { ShopTheme.OnUi(this,Nap);return; }
        int thumb=S(220);
        bool success=await ShopTheme.Load(this,()=>
        {
            var rows=new SanPhamRepository().LayTatCa().Where(x=>x.TrangThai=="Đang bán").ToList();
            var dm=new DanhMucRepository().LayTatCa().ToDictionary(d=>d.MaDM,d=>d.TenDanhMuc);
            var giam=new KhuyenMaiRepository().LayPhanTramTatCaSanPham(DateTime.Today);
            return new DuLieuPOS(rows,new HoaDonRepository().HoTroPOS(),dm,giam,DocAnh(rows,thumb));
        },result=>
        {
            hoTroPOS=result.Ready;DungThe(result);
            ketQua.Text=!hoTroPOS?"CSDL chưa hỗ trợ POS tích hợp. Cần migration 04 và 06 trước khi thanh toán; không tự cập nhật CSDL cửa hàng.":
                maDaLuu is int saved?$"Hóa đơn gần nhất: {saved}. Đã lưu thành công; có thể in lại hóa đơn.":
                "";
            ketQua.Visible=ketQua.Text.Length>0;
        },result=>result.Rows.Count==0);
        if(success)TinhLai();else HienTong();
    }

    // Ảnh thu nhỏ của sản phẩm có ảnh (đọc ở luồng nền); ảnh hỏng/thiếu thì thẻ dùng ô giữ chỗ
    private static Dictionary<int,Image> DocAnh(List<SanPham> rows,int canh)
    {
        var kq=new Dictionary<int,Image>();
        foreach(var sp in rows)
        {
            if(KhoAnhSanPham.DuongDanDayDu(sp.HinhAnh) is not string path || !File.Exists(path))continue;
            try
            {
                using var goc=AnhSanPham.Doc(path);float k=Math.Min(1f,(float)canh/Math.Max(goc.Width,goc.Height));
                kq[sp.MaSP]=new Bitmap(goc,Math.Max(1,(int)(goc.Width*k)),Math.Max(1,(int)(goc.Height*k)));
            }
            catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException) { }
        }
        return kq;
    }
    private void XoaAnh() { foreach(var c in tatCaThe) { c.Anh?.Dispose();c.Anh=null; } }

    private void DungThe(DuLieuPOS d)
    {
        the.SuspendLayout();
        XoaAnh();
        foreach(Control c in the.Controls.Cast<Control>().ToArray()) { the.Controls.Remove(c);c.Dispose(); }
        tatCaThe=d.Rows.Select(sp=>
        {
            var c=new ThePOS(sp,d.DanhMuc.GetValueOrDefault(sp.MaDM,""),d.Giam.GetValueOrDefault(sp.MaSP)) { Anh=d.Anh.GetValueOrDefault(sp.MaSP) };
            c.Click+=(_,_)=>Chay(()=>Them(c.SanPham,1));return c;
        }).ToList();
        the.Controls.AddRange(tatCaThe.ToArray());
        the.ResumeLayout();
        DungChip(d);LocThe();CapNhatTheTrongGio();
    }

    private void DungChip(DuLieuPOS d)
    {
        chips.SuspendLayout();
        foreach(Control c in chips.Controls.Cast<Control>().ToArray()) { chips.Controls.Remove(c);c.Dispose(); }
        var ten=new List<string?>{null};ten.AddRange(d.Rows.Select(r=>d.DanhMuc.GetValueOrDefault(r.MaDM)).Where(x=>!string.IsNullOrEmpty(x)).Distinct().OrderBy(x=>x));
        if(danhMucChon!=null && !ten.Contains(danhMucChon))danhMucChon=null;
        foreach(var dm in ten)
        {
            var b=ShopTheme.Nut(new Button { Text=dm??$"Tất cả · {d.Rows.Count}",Margin=new Padding(0,0,S(8),S(6)),MinimumSize=new Size(0,S(36)) },dm==danhMucChon?ShopTheme.KieuNut.Chinh:ShopTheme.KieuNut.Phu);
            b.MinimumSize=new Size(S(64),S(36));
            b.Click+=(_,_)=> { danhMucChon=dm;foreach(Button x in chips.Controls)ShopTheme.Nut(x,ReferenceEquals(x,b)?ShopTheme.KieuNut.Chinh:ShopTheme.KieuNut.Phu);LocThe(); };
            chips.Controls.Add(b);
        }
        chips.ResumeLayout();
    }

    // TV1: lọc thẻ theo chip danh mục và ô tìm (tên, mã, thương hiệu) ngay trên máy, không gọi lại CSDL
    private void LocThe()
    {
        var q=tim.Hop.Text.Trim();
        the.SuspendLayout();
        foreach(var c in tatCaThe)
            c.Visible=(danhMucChon==null || c.DanhMuc==danhMucChon) && (q.Length==0 || c.SanPham.TenSP.Contains(q,StringComparison.CurrentCultureIgnoreCase) ||
                (c.SanPham.ThuongHieu??"").Contains(q,StringComparison.CurrentCultureIgnoreCase) || c.SanPham.MaSP.ToString()==q);
        the.ResumeLayout();XepThe();
    }
    private void ThemTheDauTien() { if(tatCaThe.FirstOrDefault(c=>c.Visible && c.SanPham.SoLuongTon>0) is { } c)Chay(()=>Them(c.SanPham,1)); }

    // TV1: chia đều thẻ theo bề rộng (cột 170–230px)
    private void XepThe()
    {
        int w=the.ClientSize.Width-the.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth;if(w<=0)return;
        int gap=S(14),cot=Math.Max(2,(w+gap)/(S(170)+gap)),rong=Math.Min(S(240),(w-gap*(cot-1))/cot);
        the.SuspendLayout();
        foreach(var c in tatCaThe) { c.Width=rong;c.Height=(int)(rong*1.42);c.Margin=new Padding(0,0,gap,gap); }
        the.ResumeLayout();
    }
    private void CapNhatTheTrongGio()
    {
        foreach(var c in tatCaThe)c.TrongGio=gio.FirstOrDefault(x=>x.MaSP==c.SanPham.MaSP)?.SoLuong??0;
        soSP.Text=$"{gio.Count} sản phẩm";soSP.Visible=gio.Count>0;
    }

    private void Them(SanPham s,int them)
    {
        var cu=gio.FirstOrDefault(x=>x.MaSP==s.MaSP);int so=checked((cu?.SoLuong??0)+them);
        if(so>s.SoLuongTon)throw new ArgumentException("Không đủ tồn kho theo lần tải gần nhất.");
        if(cu==null)gio.Add(new DongPOS { MaSP=s.MaSP,TenSP=s.TenSP,SoLuong=so,DonGia=s.DonGiaBan });
        else { cu.SoLuong=so;gio.ResetBindings(); }
    }
    private void DoiSoLuong(DongPOS d,int so)
    {
        if(so<=0) { gioLuoi.CurrentCell=gioLuoi.Rows.Cast<DataGridViewRow>().First(r=>r.DataBoundItem==d).Cells["TenSP"];Bo();return; }
        var sp=tatCaThe.FirstOrDefault(c=>c.SanPham.MaSP==d.MaSP)?.SanPham;
        if(sp!=null && so>sp.SoLuongTon)throw new ArgumentException("Không đủ tồn kho theo lần tải gần nhất.");
        d.SoLuong=so;gio.ResetBindings();
    }
    private void Bo()
    {
        if(gioLuoi.CurrentRow?.DataBoundItem is not DongPOS d)return;
        // Rời ô đang chọn trước khi xóa: nếu xóa đúng dòng hiện hành, lưới còn kiểm tra dòng đó sau khi nó đã mất
        // và báo IndexOutOfRangeException ("Index 1 does not have a value").
        gioLuoi.EndEdit();gioLuoi.CurrentCell=null;
        gio.Remove(d);
    }
    private async void TinhLai()
    {
        if(IsDisposed || Disposing || binding || dangLuu)return;
        if(InvokeRequired) { ShopTheme.OnUi(this,TinhLai);return; }
        baoGia=null;HienTong();
        if(gio.Count==0) { DatThongBaoVoucher("Thêm sản phẩm để áp dụng khuyến mãi.",false);return; }
        var rows=gio.Select(d=>(d.MaSP,d.SoLuong)).ToArray();var code=voucherYeuCau;
        DatThongBaoVoucher("Đang tính khuyến mãi…",false);
        await ShopTheme.Load(this,()=>new GioHangService().Tinh(rows,code),NhanBaoGia);
        HienTong();
    }
    private void DatThongBaoVoucher(string text,bool loi) { voucherInfo.ForeColor=loi?ShopTheme.Danger:Color.FromArgb(21,128,61);voucherInfo.Text=text; }
    private void NhanBaoGia(KetQuaGioHang result)
    {
        baoGia=result;binding=true;
        try
        {
            foreach(var d in gio)
            {
                var fresh=result.Dong.FirstOrDefault(x=>x.MaSP==d.MaSP);
                if(fresh==null)continue;
                d.TenSP=fresh.TenSP;d.DonGia=fresh.DonGia;d.GiamGia=fresh.PhanTramGiam;d.ThanhTien=fresh.ThanhTien;
            }
            gio.ResetBindings();
        }
        finally { binding=false; }
        var text=result.LoiVoucher??(result.MaVoucher!=null?$"Đã áp dụng {result.MaVoucher}":result.VoucherYeuCau!=null?"Mã hợp lệ nhưng chưa được dùng: đang áp dụng giảm theo ngưỡng đơn hàng có lợi bằng hoặc hơn; mã không bị trừ lượt.":"Đã tự áp giảm giá sản phẩm · ưu đãi tốt nhất");
        if(result.CanhBao.Count>0)text+="\n"+string.Join(" ",result.CanhBao);
        DatThongBaoVoucher(text,result.LoiVoucher!=null);HienTong();
    }
    private void HienTong()
    {
        if(IsDisposed || Disposing || luu==null)return;
        if(InvokeRequired) { ShopTheme.OnUi(this,HienTong);return; }
        decimal total=baoGia?.TongThanhToan??0;
        tamTinh.Text=DinhDang.Tien(baoGia?.TienHangTruocGiam??gio.Sum(d=>d.SoLuong*d.DonGia));
        giamSP.Text=baoGia is { TienGiamSanPham:>0 }?"−"+DinhDang.Tien(baoGia.TienGiamSanPham):"0 đ";
        giamSP.ForeColor=baoGia is { TienGiamSanPham:>0 }?Color.FromArgb(21,128,61):ShopTheme.Ink;
        giamHD.Text=baoGia is { TienGiamHoaDon:>0 }?"−"+DinhDang.Tien(baoGia.TienGiamHoaDon):"0 đ";
        giamHD.ForeColor=baoGia is { TienGiamHoaDon:>0 }?Color.FromArgb(21,128,61):ShopTheme.Ink;
        nhanGiamHD.Text="Voucher / ưu đãi hóa đơn"+(baoGia?.TenGiamHoaDon is string ten?$" ({ten})":"");
        tongTien.Text=gio.Count>0 && baoGia==null?"…":DinhDang.Tien(total);
        bool du=tien.Value>=total;
        nhanTienThua.Text=du?"Tiền thừa trả khách":"Khách còn thiếu";
        tienThua.Text=DinhDang.Tien(du?tien.Value-total:total-tien.Value);tienThua.ForeColor=du?Color.FromArgb(21,128,61):ShopTheme.Danger;
        luu.Text=total>0?$"Thanh toán tiền mặt · {DinhDang.Tien(total)}":"Thanh toán tiền mặt";
        bool sameCode=MaVoucher()==voucherYeuCau;
        luu.Enabled=hoTroPOS && !dangLuu && baoGia is { CoTheDatHang:true,LoiVoucher:null } && baoGia.Dong.Count==gio.Count && sameCode && tien.Value>=total;
        boMa.Visible=voucherYeuCau!=null;
        if(!sameCode)DatThongBaoVoucher("Mã đã sửa. Bấm Áp dụng hoặc Bỏ mã trước khi thanh toán.",true);
        DungGoiY(total);
    }

    // TV1: nút tiền gợi ý: Đủ tiền và các mệnh giá làm tròn lên (100.000 / 500.000 / 1.000.000)
    private decimal goiYCho=-1;
    private void DungGoiY(decimal total)
    {
        if(total==goiYCho)return;goiYCho=total;
        goiY.SuspendLayout();
        foreach(Control c in goiY.Controls.Cast<Control>().ToArray()) { goiY.Controls.Remove(c);c.Dispose(); }
        if(total>0)
        {
            var muc=new List<(string,decimal)>{("Đủ tiền",total)};
            foreach(var buoc in new[]{100_000m,500_000m,1_000_000m})
            {
                var v=Math.Ceiling(total/buoc)*buoc;
                if(v>total && muc.All(m=>m.Item2!=v))muc.Add((v.ToString("#,##0",ShopTheme.Vietnamese),v));
            }
            foreach(var (chu,v) in muc.Take(4))
            {
                var b=ShopTheme.Nut(new Button { Text=chu,Margin=new Padding(0,0,S(8),S(4)) },ShopTheme.KieuNut.Phu);b.MinimumSize=new Size(S(70),S(36));
                b.Click+=(_,_)=>tien.Value=v;goiY.Controls.Add(b);
            }
        }
        goiY.ResumeLayout();
    }
    // SV4: retain the exact confirmed quote/token on uncertain failures; successful retry reads saved history.
    private async void ThanhToan()
    {
        try
        {
            if(dangLuu)return;
            if(!QuyenForm.DuQuyen(Quyen))return;
            if(!hoTroPOS || baoGia==null || !baoGia.CoTheDatHang || baoGia.LoiVoucher!=null || baoGia.Dong.Count!=gio.Count || MaVoucher()!=voucherYeuCau)
                throw new InvalidOperationException("Hãy áp dụng mã và xem lại báo giá hợp lệ trước khi thanh toán.");
            var quote=baoGia;var cash=tien.Value;var employee=PhienDangNhap.MaNV;var token=yeuCau;
            if(cash<quote.TongThanhToan)throw new ArgumentException("Khách chưa đưa đủ tiền.");
            if(!Sv4Ui.XacNhan(this,$"Lưu hóa đơn và thu {quote.TongThanhToan:N0} đồng?"))return;
            dangLuu=true;luu.Enabled=false;
            bool changed=false;
            var success=await ShopTheme.Load(this,()=>
            {
                try { return (Ma:(int?)new HoaDonRepository().ThanhToanPOS(employee,quote,cash,token),Moi:(KetQuaGioHang?)null); }
                catch(GiaThanhToanThayDoiException ex) { return (Ma:(int?)null,Moi:(KetQuaGioHang?)ex.GioMoi); }
            },result=>
            {
                if(result.Moi!=null)
                {
                    changed=true;NhanBaoGia(result.Moi);ketQua.Text="Báo giá đã thay đổi, chưa thu tiền. Kiểm tra tổng mới và bấm Thanh toán để xác nhận lại.";ketQua.Visible=true;return;
                }
                maDaLuu=result.Ma;ketQua.Text=$"Đã lưu hóa đơn {maDaLuu}. Có thể in lại hóa đơn hoặc xuất lại từ Đơn hàng.";ketQua.Visible=true;
                binding=true;try { gio.Clear();tien.Value=0;voucher.Clear(); }finally { binding=false; }
                voucherYeuCau=null;baoGia=null;yeuCau=Guid.NewGuid();
            });
            dangLuu=false;
            if(success && !changed)Nap();
        }
        catch(Exception ex) { MessageBox.Show(this,LoiCsdl.ThongBao(ex),"Không thể thanh toán",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        finally { dangLuu=false;HienTong(); }
    }
    private void Moi()
    {
        if(!Sv4Ui.XacNhan(this,"Bắt đầu giỏ mới? Nếu thanh toán trước bị lỗi kết nối, kiểm tra Đơn hàng trước để tránh bán lại."))return;
        binding=true;try { gio.Clear();tien.Value=0;voucher.Clear(); }finally { binding=false; }
        voucherYeuCau=null;baoGia=null;yeuCau=Guid.NewGuid();Nap();HienTong();
    }
    private void Xuat()
    {
        if(maDaLuu is not int ma)throw new ArgumentException("Chưa lưu hóa đơn trong phiên này. Hóa đơn cũ có thể xuất từ Đơn hàng.");
        using var d=new SaveFileDialog { Filter="PDF|*.pdf",FileName=$"HoaDon_{ma}.pdf" };if(d.ShowDialog(this)!=DialogResult.OK)return;
        GhiPdf(d.FileName,ma);
    }
    private async void GhiPdf(string path,int ma)
    {
        var success=await ShopTheme.Load(this,()=> { var r=new HoaDonRepository();XuatTaiLieu.HoaDonPdf(path,r.LayTheoMa(ma)!,r.LayChiTietHienThi(ma));return true; },_=>{});
        if(success)MessageBox.Show(this,"Đã xuất PDF.");
    }
}
