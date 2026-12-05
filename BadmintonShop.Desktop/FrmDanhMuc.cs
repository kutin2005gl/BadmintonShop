using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// SV4: màn Danh mục theo bản thiết kế: ô tìm, danh sách trong thẻ bên trái, panel thêm/sửa bên phải.
public class FrmDanhMuc : Form, IUnsavedWork, ITrangCoTieuDe
{
    private DataGridView grid=null!;private TextBox ten=null!,moTa=null!;private Label maNhan=null!,maPhu=null!;private int ma;
    private string original="\n";private OTimKiem search=null!;private List<DanhMuc> all=[];
    private Dictionary<int,int> soSP=new();
    private readonly System.Windows.Forms.Timer hoanTim=new() { Interval=250 };
    private readonly Button nutThem;
    public bool HasUnsavedWork => $"{ten.Text}\n{moTa.Text}"!=original;
    private const ChucNang Quyen=ChucNang.SanPhamDanhMucKhuyenMai;

    public string? PhuDe => all.Count==0?null:$"{all.Count:N0} danh mục · {soSP.Values.Sum():N0} sản phẩm";
    public IReadOnlyList<Control> NutTieuDe => [nutThem];
    public event EventHandler? TieuDeDoi;

    public FrmDanhMuc()
    {
        nutThem=ShopTheme.Nut(new Button { Text="Thêm danh mục" },ShopTheme.KieuNut.Chinh,"\uE710");
        nutThem.Click+=(_,_)=>TaoMoi();
        InitializeComponent();
    }
    private int S(int v)=>LogicalToDeviceUnits(v);

    // SV4: chỉ dựng giao diện trong constructor, dữ liệu/quyền xử lý OnLoad.
    private void InitializeComponent()
    {
        Text="Danh mục sản phẩm";Size=new Size(1100,650);MinimumSize=new Size(860,500);AutoScaleMode=AutoScaleMode.Font;
        BackColor=ShopTheme.Background;Padding=new Padding(S(32),0,S(28),S(16));

        // ---- ô tìm ----
        search=new OTimKiem("Tìm tên hoặc mô tả danh mục") { Width=S(340) };
        search.Hop.TextChanged+=(_,_)=> { hoanTim.Stop();hoanTim.Start(); };
        search.Hop.KeyDown+=(_,e)=> { if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;hoanTim.Stop();Loc(); } };
        // đang sửa dở thì không tự lọc (tránh hỏi liên tục khi gõ); nhấn Enter để lọc
        hoanTim.Tick+=(_,_)=> { hoanTim.Stop();if(!HasUnsavedWork)ApDungLoc(); };
        var taiLai=ShopTheme.Nut(new Button { Text="Tải lại" },ShopTheme.KieuNut.Nhat,"\uE72C");
        taiLai.Click+=(_,_)=>Chay(Nap);
        var thanhLoc=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,BackColor=ShopTheme.Background,Padding=new Padding(0,S(4),0,S(12)) };
        foreach(Control c in new Control[]{search,taiLai}) { c.Margin=new Padding(0,0,S(10),S(6));thanhLoc.Controls.Add(c); }

        // ---- danh sách ----
        grid=LuoiTrang.Tao();
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name="SoSP",ReadOnly=true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name="Sua",ReadOnly=true });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name="Xoa",ReadOnly=true });
        grid.DataBindingComplete+=(_,_)=>DinhDangCot();
        grid.CellPainting+=VeO;
        grid.CellClick+=(_,e)=>BamO(e.RowIndex,e.ColumnIndex);
        grid.CellMouseEnter+=(_,e)=>grid.Cursor=e.RowIndex>=0 && e.ColumnIndex>=0 && grid.Columns[e.ColumnIndex].Name is "Sua" or "Xoa"?Cursors.Hand:Cursors.Default;
        grid.CellToolTipTextNeeded+=(_,e)=> { if(e.RowIndex>=0 && e.ColumnIndex>=0)e.ToolTipText=grid.Columns[e.ColumnIndex].Name switch { "Sua"=>"Sửa danh mục","Xoa"=>"Xóa danh mục",_=>e.ToolTipText }; };
        var theBang=new TheTrang { Dock=DockStyle.Fill,Padding=new Padding(1,S(6),1,S(6)) };
        theBang.Controls.Add(grid);

        // ---- panel thêm / sửa ----
        ten=new TextBox { MaxLength=100,AccessibleName="Tên danh mục" };
        moTa=new TextBox { MaxLength=255,Multiline=true,AccessibleName="Mô tả" };
        maNhan=new Label { Text="Danh mục mới",AutoSize=true,Font=ShopTheme.Face("Segoe UI",13f,FontStyle.Bold),ForeColor=ShopTheme.Ink,BackColor=ShopTheme.Surface,Margin=new Padding(0,0,0,2) };
        maPhu=new Label { Text="Chưa có mã",AutoSize=true,ForeColor=ShopTheme.Muted,BackColor=ShopTheme.Surface,Margin=Padding.Empty };
        var oTen=new ONhap(ten);var oMoTa=new ONhap(moTa);
        var huy=ShopTheme.Nut(new Button { Text="Hủy",Dock=DockStyle.Fill,Margin=new Padding(0,0,S(8),0) },ShopTheme.KieuNut.Phu,null,new Size(S(120),S(42)));
        huy.Click+=(_,_)=>TaoMoi();
        var luu=ShopTheme.Nut(new Button { Text="Lưu",Dock=DockStyle.Fill,Margin=new Padding(S(8),0,0,0) },ShopTheme.KieuNut.Chinh,null,new Size(S(120),S(42)));
        luu.Click+=(_,_)=>Chay(Luu);
        var hangNut=new TableLayoutPanel { ColumnCount=2,RowCount=1,Height=S(42),BackColor=ShopTheme.Surface,Margin=new Padding(0,S(18),0,0) };
        hangNut.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));hangNut.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        hangNut.Controls.Add(huy,0,0);hangNut.Controls.Add(luu,1,0);

        var form=new TableLayoutPanel { Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,BackColor=ShopTheme.Surface };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var c in new Control[]{maNhan,maPhu,LuoiTrang.NhanNhap("Tên danh mục *"),oTen,LuoiTrang.NhanNhap("Mô tả"),oMoTa,hangNut})
        { if(c is not Label)c.Anchor=AnchorStyles.Left|AnchorStyles.Right;form.Controls.Add(c); }
        var theSua=new TheTrang { Dock=DockStyle.Top,Height=S(368),Padding=new Padding(S(20),S(18),S(20),S(18)) };
        theSua.Controls.Add(form);

        var ghiChu=new Label { Dock=DockStyle.Top,Height=S(64),BackColor=ShopTheme.Current.WarnBg,ForeColor=ShopTheme.Warn,Padding=new Padding(S(14),S(10),S(14),S(8)),
            Text="Chỉ xóa được danh mục chưa có sản phẩm. Hãy chuyển sản phẩm sang danh mục khác trước." };
        var phai=new Panel { Dock=DockStyle.Right,Width=S(344),Padding=new Padding(S(16),0,0,0),BackColor=ShopTheme.Background,AutoScroll=true };
        phai.Controls.Add(ghiChu);phai.Controls.Add(new Panel { Dock=DockStyle.Top,Height=S(12) });phai.Controls.Add(theSua);

        Controls.Add(theBang);Controls.Add(phai);Controls.Add(thanhLoc);ShopTheme.Apply(this);
        FormClosing+=(_,e)=> { if(HasUnsavedWork && !Sv4Ui.XacNhan(this,"Bỏ thay đổi danh mục chưa lưu?"))e.Cancel=true; };
        FormClosed+=(_,_)=>hoanTim.Dispose();
        grid.RowValidating+=(_,e)=> { if(HasUnsavedWork && !Sv4Ui.XacNhan(this,"Bỏ thay đổi danh mục trước khi chọn dòng khác?"))e.Cancel=true; };
        grid.SelectionChanged+=(_,_)=> { if(grid.CurrentRow is { Selected:true,DataBoundItem:DanhMuc d })HienSua(d); };
    }
    private void HienSua(DanhMuc d)
    {
        ma=d.MaDM;maNhan.Text="Sửa danh mục";maPhu.Text=$"{MaHienThi(ma)} · {soSP.GetValueOrDefault(ma):N0} sản phẩm";
        ten.Text=d.TenDanhMuc;moTa.Text=d.MoTa;original=$"{ten.Text}\n{moTa.Text}";
    }
    private static string MaHienThi(int ma)=>$"DM-{ma:00}";

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);if(DesignMode || !QuyenForm.KiemTraKhiMo(this,Quyen))return;Chay(Nap);
    }
    // SV4: tải lại sau ghi để phản ánh tên đã chuẩn hóa.
    private async void Nap()
    {
        if(HasUnsavedWork && !Sv4Ui.XacNhan(this,"Tải lại và bỏ thay đổi chưa lưu?"))return;
        // số sản phẩm của từng danh mục chỉ để hiển thị
        await ShopTheme.Load(this,()=>(Rows:new DanhMucRepository().LayTatCa(),
                Dem:new SanPhamRepository().LayDanhSachHienThi().Rows.Cast<System.Data.DataRow>().GroupBy(r=>Convert.ToInt32(r["MaDM"])).ToDictionary(g=>g.Key,g=>g.Count())),
            kq=> { all=kq.Rows;soSP=kq.Dem;ApDungLoc();Moi();TieuDeDoi?.Invoke(this,EventArgs.Empty); },kq=>kq.Rows.Count==0);
    }
    private void Loc() { if(HasUnsavedWork && !Sv4Ui.XacNhan(this,"Lọc lại và bỏ thay đổi danh mục chưa lưu?"))return;ApDungLoc();Moi(); }
    private void ApDungLoc() { var keyword=search.Hop.Text.Trim();grid.DataSource=all.Where(d=>$"{d.TenDanhMuc} {d.MoTa}".Contains(keyword,StringComparison.CurrentCultureIgnoreCase)).ToList(); }
    private void TaoMoi() { if(!HasUnsavedWork || Sv4Ui.XacNhan(this,"Bỏ thay đổi để tạo danh mục mới?"))Moi(); }
    private void Moi() { ma=0;maNhan.Text="Danh mục mới";maPhu.Text="Chưa có mã";ten.Clear();moTa.Clear();original="\n";grid.ClearSelection();ten.Focus(); }
    private void Chay(Action a)=>Sv4Ui.Chay(this,Quyen,a);

    private void DinhDangCot()
    {
        LuoiTrang.DinhDang(grid,68,("TenDanhMuc","Danh mục",100,240,false),("SoSP","Số sản phẩm",0,110,true),("MaDM","Mã",0,90,false),
            ("Sua","",0,44,false),("Xoa","",0,52,false));
    }
    private void VeO(object? sender,DataGridViewCellPaintingEventArgs e)
    {
        if(e.RowIndex<0 || e.ColumnIndex<0 || e.Graphics==null || grid.Rows[e.RowIndex].DataBoundItem is not DanhMuc d)return;
        var cot=grid.Columns[e.ColumnIndex].Name;var t=ShopTheme.Current;var cb=e.CellBounds;
        if(cot is not ("TenDanhMuc" or "SoSP" or "MaDM" or "Sua" or "Xoa"))return;
        var g=LuoiTrang.BatDau(grid,e,cot=="TenDanhMuc");
        var f=ShopTheme.Face("Segoe UI",10f);
        switch(cot)
        {
            case "TenDanhMuc":
            {
                int o=S(42);var icon=new Rectangle(cb.X+S(18),cb.Y+(cb.Height-o)/2,o,o);
                using(var p=ShopTheme.BoGoc(icon,S(9)))using(var b=new SolidBrush(VeChung.MauAnh(d.MaDM)))g.FillPath(b,p);
                LuoiTrang.BieuTuong(g,"\uE8FD",icon,t.Accent,12f);
                var f1=ShopTheme.Face("Segoe UI Semibold",10.5f);var f2=ShopTheme.Face("Segoe UI",9.5f);
                bool coMoTa=!string.IsNullOrWhiteSpace(d.MoTa);
                int x=icon.Right+S(14),w=cb.Right-x-S(6),y=cb.Y+(cb.Height-LuoiTrang.CaoChu(g, f1)-(coMoTa?LuoiTrang.CaoChu(g, f2):0))/2;
                TextRenderer.DrawText(g,d.TenDanhMuc,f1,new Rectangle(x,y,w,LuoiTrang.CaoChu(g, f1)),t.Ink,LuoiTrang.Chu);
                if(coMoTa)TextRenderer.DrawText(g,d.MoTa,f2,new Rectangle(x,y+LuoiTrang.CaoChu(g, f1),w,LuoiTrang.CaoChu(g, f2)),t.Muted,LuoiTrang.Chu);
                break;
            }
            case "SoSP":
                TextRenderer.DrawText(g,soSP.GetValueOrDefault(d.MaDM).ToString("N0"),f,new Rectangle(cb.X,cb.Y,cb.Width-S(8),cb.Height),t.Ink,
                    LuoiTrang.Chu|TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
                break;
            case "MaDM":
                TextRenderer.DrawText(g,MaHienThi(d.MaDM),f,new Rectangle(cb.X+S(16),cb.Y,cb.Width-S(18),cb.Height),t.Ink,LuoiTrang.Chu|TextFormatFlags.VerticalCenter);
                break;
            default:
                LuoiTrang.BieuTuong(g,cot=="Sua"?"\uE70F":"\uE74D",cb,t.Muted);
                break;
        }
        LuoiTrang.KetThuc(e);
    }
    private void BamO(int row,int col)
    {
        if(row<0 || col<0 || grid.Rows[row].DataBoundItem is not DanhMuc d)return;
        var cot=grid.Columns[col].Name;
        // Chỉ thao tác khi dòng đã thật sự được chọn (người dùng có thể giữ lại bản nháp đang sửa)
        if(grid.CurrentRow?.Index!=row || cot is not ("Sua" or "Xoa"))return;
        if(ma!=d.MaDM)HienSua(d);
        if(cot=="Sua")ten.Focus();else Chay(Xoa);
    }

    private void Luu()
    {
        var d=new DanhMuc { MaDM=ma,TenDanhMuc=ten.Text,MoTa=moTa.Text };
        QuyTacBanHang.BatBuoc(d.TenDanhMuc,100,"Tên danh mục");
        if(!Sv4Ui.XacNhan(this,"Lưu danh mục này?"))return;Ghi(()=>new DanhMucRepository().Luu(d));
    }
    private async void Ghi(Action action)
    {
        var success=await ShopTheme.Load(this,()=> { action();return true; },_=> { original=$"{ten.Text}\n{moTa.Text}"; });if(success)Nap();
    }
    private void Xoa()
    {
        if(ma==0)throw new ArgumentException("Hãy chọn danh mục.");
        if(!Sv4Ui.XacNhan(this,$"Xóa danh mục {ten.Text}?"))return;var id=ma;Ghi(()=>new DanhMucRepository().Xoa(id));
    }
}
