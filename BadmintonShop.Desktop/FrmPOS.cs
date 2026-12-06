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
    private Label tongTien=null!,tamTinh=null!,giamSP=null!,giamHD=null!,nhanGiamHD=null!,tienThua=null!,nhanTienThua=null!,ketQua=null!,voucherInfo=null!,soSP=null!,soHang=null!;
    private Panel infoVoucher=null!;private FlowLayoutPanel chips=null!,the=null!,goiY=null!;private Button luu=null!,boMa=null!,apDung=null!,tiep=null!;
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

    // TV1: dựng màn bán tại quầy và nối thao tác giỏ hàng với nghiệp vụ.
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
        tim.Hop.KeyDown+=(_,e)=> { if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;hoanTim.Stop();LocThe();ThemTheDauTien(); } };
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

        // ---- phải: giỏ hàng (dòng hàng + voucher cuộn được; tổng tiền và nút thanh toán luôn hiện ở đáy) ----
        var theGio=new TheTrang { Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(1,S(6),1,S(6)) };
        var cuon=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=t.Surface,Padding=new Padding(S(22),S(14),S(22),S(6)) };

        var dau=new Panel { Dock=DockStyle.Top,Height=S(64),BackColor=t.Surface };
        var oIcon=new Panel { Size=new Size(S(44),S(44)),Location=new Point(0,S(4)),BackColor=t.Surface };
        oIcon.Paint+=(_,e)=>
        {
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;var r=new Rectangle(0,0,oIcon.Width-1,oIcon.Height-1);
            using(var p=ShopTheme.BoGoc(r,S(10)))using(var b=new SolidBrush(t.SurfaceAlt))g.FillPath(b,p);
            TextRenderer.DrawText(g,"",ShopTheme.IconFace(15f),r,t.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        };
        var tieuDe=new Label { Text="Giỏ hàng",AutoSize=true,Font=ShopTheme.Face("Segoe UI",15f,FontStyle.Bold),ForeColor=t.Ink,BackColor=t.Surface,Location=new Point(S(56),S(2)),UseMnemonic=false };
        soSP=new Label { AutoSize=false,AutoEllipsis=true,Size=new Size(S(160),S(22)),Font=ShopTheme.Face("Segoe UI",9.5f),ForeColor=t.Muted,BackColor=t.Surface,Location=new Point(S(56),S(38)),UseMnemonic=false };
        var gioMoi=ShopTheme.Nut(new Button { Text="Giỏ mới",Anchor=AnchorStyles.Top|AnchorStyles.Right },ShopTheme.KieuNut.Chu,"");
        gioMoi.Click+=(_,_)=>Chay(Moi);
        dau.Controls.Add(oIcon);dau.Controls.Add(tieuDe);dau.Controls.Add(soSP);dau.Controls.Add(gioMoi);
        dau.Resize+=(_,_)=> { gioMoi.Location=new Point(dau.Width-gioMoi.Width,0);soSP.Width=Math.Max(S(40),dau.Width-soSP.Left); };
        tieuDe.SizeChanged+=(_,_)=>soSP.Top=Math.Max(tieuDe.Bottom,gioMoi.Bottom)+S(1);

        gioLuoi=new LuoiGioPOS { DataSource=gio };
        gioLuoi.CellMouseClick+=(_,e)=>
        {
            if(e.RowIndex<0 || gioLuoi.Rows[e.RowIndex].DataBoundItem is not DongPOS d)return;
            var cell=gioLuoi.GetCellDisplayRectangle(e.ColumnIndex,e.RowIndex,false);var (tru,cong)=VeGioPOS.VungNut(gioLuoi.LogicalToDeviceUnits,cell);
            var p=new Point(cell.X+e.X,cell.Y+e.Y);
            if(tru.Contains(p))Chay(()=>DoiSoLuong(d,d.SoLuong-1));else if(cong.Contains(p))Chay(()=>DoiSoLuong(d,d.SoLuong+1));
            else if(VeGioPOS.VungXoa(gioLuoi.LogicalToDeviceUnits,cell).Contains(p))Chay(()=> { gioLuoi.CurrentCell=gioLuoi.Rows[e.RowIndex].Cells[0];Bo(); });
        };
        gioLuoi.KeyDown+=(_,e)=>
        {
            if(gioLuoi.CurrentRow?.DataBoundItem is not DongPOS d)return;
            if(e.KeyCode==Keys.Delete) { Chay(Bo);e.Handled=true; }
            else if(e.KeyCode is Keys.Add or Keys.Oemplus) { Chay(()=>DoiSoLuong(d,d.SoLuong+1));e.Handled=true; }
            else if(e.KeyCode is Keys.Subtract or Keys.OemMinus) { Chay(()=>DoiSoLuong(d,d.SoLuong-1));e.Handled=true; }
        };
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
        var khoiTong=new Panel { Dock=DockStyle.Fill,BackColor=t.SurfaceAlt,Padding=new Padding(S(16),S(8),S(16),S(8)) };
        // TV1: tạo nhãn cho phần tổng tiền.
        Label Nhan(string s)=>new() { Text=s,AutoSize=false,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=t.Muted,BackColor=t.SurfaceAlt,UseMnemonic=false };
        // TV1: tạo ô hiển thị số tiền.
        Label GiaTri(string ten)=>new() { AutoSize=true,Dock=DockStyle.Right,TextAlign=ContentAlignment.MiddleRight,ForeColor=t.Ink,BackColor=t.SurfaceAlt,AccessibleName=ten,UseMnemonic=false };
        // TV1: ghép nhãn bên trái và số tiền bên phải thành một dòng của khối tổng tiền.
        Panel Dong(Label nhan,Label giaTri,int cao) { var h=new Panel { Dock=DockStyle.Top,Height=S(cao),BackColor=t.SurfaceAlt };h.Controls.Add(nhan);h.Controls.Add(giaTri);return h; }
        tamTinh=GiaTri("Tạm tính");giamSP=GiaTri("Giảm theo sản phẩm");giamHD=GiaTri("Voucher / ưu đãi hóa đơn");nhanGiamHD=Nhan("Voucher / ưu đãi hóa đơn");
        tongTien=GiaTri("Tổng thanh toán");tongTien.Font=ShopTheme.Face("Segoe UI",15f,FontStyle.Bold);
        var nhanTong=Nhan("Tổng thanh toán");nhanTong.Font=ShopTheme.Face("Segoe UI Semibold",10.5f);nhanTong.ForeColor=t.Ink;
        var vach=new Panel { Height=1,Dock=DockStyle.Top,BackColor=t.Line };
        // Dock=Top: thêm theo thứ tự ngược (cái thêm sau nằm trên)
        foreach(var c in new Control[]{Dong(Nhan("Tạm tính"),tamTinh,26),Dong(Nhan("Giảm theo sản phẩm"),giamSP,26),Dong(nhanGiamHD,giamHD,26),new Panel { Dock=DockStyle.Top,Height=S(6),BackColor=t.SurfaceAlt },vach,Dong(nhanTong,tongTien,44)}.Reverse())khoiTong.Controls.Add(c);
        var boTong=new TheTrang { Dock=DockStyle.Top,BanKinh=10,Padding=new Padding(S(2)),Height=S(26*3+6+1+44+16+4) };
        boTong.Controls.Add(khoiTong);

        // tiền khách đưa
        var nhanDua=new Label { Dock=DockStyle.Left,Text="Khách đưa",Width=S(84),TextAlign=ContentAlignment.MiddleLeft,ForeColor=t.Ink,BackColor=t.Surface,UseMnemonic=false };
        tien=new NumericUpDown { Maximum=999999999999999999m,ThousandsSeparator=true,BorderStyle=BorderStyle.None,Font=ShopTheme.Face("Segoe UI",12f),AccessibleName="Tiền khách đưa",Width=S(200) };
        var oTien=new KhungO() { Dock=DockStyle.Fill,AutoSize=false,Height=S(46),Padding=new Padding(S(12),S(10),S(12),S(4)) };oTien.Controls.Add(tien);
        oTien.Resize+=(_,_)=>tien.Width=Math.Max(S(80),oTien.ClientSize.Width-oTien.Padding.Horizontal-S(30));
        var donVi=new Label { Text="đ",AutoSize=true,ForeColor=t.Muted,BackColor=t.Surface,Margin=new Padding(S(4),S(2),0,0) };oTien.Controls.Add(donVi);
        goiY=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,WrapContents=true,BackColor=t.Surface,Padding=new Padding(0,S(6),0,0) };
        var hangThua=new Panel { Dock=DockStyle.Top,Height=S(38),BackColor=t.Surface };
        nhanTienThua=new Label { Dock=DockStyle.Left,AutoSize=true,Text="Tiền thừa trả khách",ForeColor=t.Muted,BackColor=t.Surface,Padding=new Padding(0,S(10),0,0),Font=ShopTheme.Face("Segoe UI",10.5f) };
        tienThua=new Label { Dock=DockStyle.Right,AutoSize=true,Font=ShopTheme.Face("Segoe UI",13f,FontStyle.Bold),ForeColor=Color.FromArgb(21,128,61),BackColor=t.Surface,Padding=new Padding(0,S(4),0,0),AccessibleName="Tiền thừa" };
        hangThua.Controls.Add(nhanTienThua);hangThua.Controls.Add(tienThua);

        luu=ShopTheme.Nut(new Button { Text="Thanh toán",Dock=DockStyle.Fill,Margin=Padding.Empty,AccessibleName="Thanh toán" },ShopTheme.KieuNut.Chinh,"\uE8C7",new Size(S(120),S(50)));
        luu.Font=ShopTheme.Face("Segoe UI Semibold",10.5f);luu.Click+=(_,_)=>Chay(ThanhToan);
        // "Tiếp tục mua sắm" = quay lại ô tìm sản phẩm để thêm tiếp
        tiep=ShopTheme.Nut(new Button { Text="Tiếp tục mua sắm",AccessibleName="Tiếp tục mua sắm",Anchor=AnchorStyles.Left,Margin=new Padding(0,0,S(8),0) },ShopTheme.KieuNut.Phu,"\uE72B");
        tiep.AutoSizeMode=AutoSizeMode.GrowAndShrink;tiep.MinimumSize=new Size(S(48),S(50));
        tiep.Click+=(_,_)=> { tim.Hop.Focus();tim.Hop.SelectAll(); };
        var chan=new TableLayoutPanel { Dock=DockStyle.Top,Height=S(50),ColumnCount=2,RowCount=1,BackColor=t.Surface,Margin=Padding.Empty };
        chan.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));chan.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));chan.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        chan.Controls.Add(tiep,0,0);chan.Controls.Add(luu,1,0);
        // hẹp thì rút gọn chữ nút "Tiếp tục" để nút thanh toán còn đủ chỗ
        chan.Resize+=(_,_)=> { var chu=chan.Width<S(330)?"":chan.Width<S(390)?"Tiếp tục":"Tiếp tục mua sắm";if(tiep.Text!=chu)tiep.Text=chu; };
        var inLai=new LinkLabel { Text="In lại hóa đơn gần nhất",Dock=DockStyle.Top,Height=S(40),TextAlign=ContentAlignment.MiddleCenter,LinkBehavior=LinkBehavior.HoverUnderline,
            LinkColor=t.Accent,ActiveLinkColor=t.Accent,BackColor=t.Surface,Font=ShopTheme.Face("Segoe UI Semibold",10f) };
        inLai.LinkClicked+=(_,_)=>Chay(Xuat);

        // card "Sản phẩm (N)": hàng tiêu đề nhạt + lưới dòng hàng (tối đa 4 dòng, hơn thì cuộn trong lưới)
        soHang=new Label { Dock=DockStyle.Fill,Text="Sản phẩm (0)",Font=ShopTheme.Face("Segoe UI Semibold",11f),ForeColor=t.Ink,BackColor=t.SurfaceAlt,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(S(12),0,0,0),UseMnemonic=false };
        var dauThe=new Panel { Dock=DockStyle.Top,Height=S(40),BackColor=t.SurfaceAlt };dauThe.Controls.Add(soHang);
        var theHang=new TheTrang { Dock=DockStyle.Top,BanKinh=10,Padding=new Padding(S(2)) };
        theHang.Controls.Add(gioLuoi);theHang.Controls.Add(dauThe);
        // TV1: cao thẻ = tiêu đề + lưới (lưới tự đổi chiều cao theo số dòng).
        void CanThe() => theHang.Height=dauThe.Height+gioLuoi.Height+theHang.Padding.Vertical;
        gioLuoi.SizeChanged+=(_,_)=>CanThe();CanThe();

        // TV1: tạo khoảng cách dọc giữa các phần của giỏ.
        Control Cach(int h)=>new Panel { Dock=DockStyle.Top,Height=S(h),BackColor=t.Surface };
        var vachGio=new Panel { Dock=DockStyle.Top,Height=1,BackColor=t.Line };
        // Dock=Top: thêm theo thứ tự ngược (cái thêm sau nằm trên)
        foreach(var c in new Control[]{dau,theHang,Cach(14),hangVoucher,infoVoucher,Cach(8),inLai}.Reverse())cuon.Controls.Add(c);
        // đáy cố định: tổng tiền, tiền khách đưa, nút thanh toán (không cuộn mất khi giỏ dài)
        var duoi=new Panel { Dock=DockStyle.Bottom,BackColor=t.Surface,Padding=new Padding(S(22),0,S(22),S(10)),Height=S(320) };
        var hangDua=new Panel { Dock=DockStyle.Top,Height=S(46),BackColor=t.Surface };hangDua.Controls.Add(oTien);hangDua.Controls.Add(nhanDua);
        var phanDuoi=new Control[]{vachGio,Cach(8),boTong,Cach(6),hangDua,goiY,hangThua,Cach(2),chan};
        // TV1: đặt chiều cao đáy bằng tổng chiều cao các phần (goiY tự xuống dòng nên cao thay đổi theo bề rộng).
        void CanDuoi() { int h=duoi.Padding.Vertical;foreach(Control c in phanDuoi)h+=c.Height;if(duoi.Height!=h)duoi.Height=h; }
        foreach(var c in phanDuoi.Reverse()) { duoi.Controls.Add(c);c.SizeChanged+=(_,_)=>CanDuoi(); }
        CanDuoi();
        theGio.Controls.Add(cuon);theGio.Controls.Add(duoi);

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
    // TV1: cập nhật số lượng trong giỏ trên thẻ sản phẩm, phụ đề "N sản phẩm trong giỏ" và tiêu đề card "Sản phẩm (N)".
    private void CapNhatTheTrongGio()
    {
        foreach(var c in tatCaThe)c.TrongGio=gio.FirstOrDefault(x=>x.MaSP==c.SanPham.MaSP)?.SoLuong??0;
        soSP.Text=gio.Count>0?$"{gio.Count} sản phẩm trong giỏ":"Chưa có sản phẩm trong giỏ";soHang.Text=$"Sản phẩm ({gio.Count})";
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
    // TV1: hiển thị tạm tính, giảm giá, tổng thanh toán, tiền thừa và nút "Thanh toán · tổng" theo báo giá hiện tại.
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
        luu.Text=total>0?$"Thanh toán · {DinhDang.Tien(total)}":"Thanh toán";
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
