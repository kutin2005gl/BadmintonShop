using System.Data;
using System.Drawing.Drawing2D;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;

namespace BadmintonShop.Desktop;

// TV1: màn Sản phẩm theo bản thiết kế Figma: 4 thẻ đếm trạng thái (bấm để lọc nhanh), hàng lọc (tìm + 4 ô chọn),
// bảng trong thẻ trắng: ảnh + tên + "Mã SP · đơn vị", danh mục, thương hiệu, giá, tồn kho có thanh mức, trạng thái, nút sửa / thêm.
// Nghiệp vụ SV4 giữ nguyên: bộ nhớ phiên, lọc LINQ (không ghép chuỗi DataView), tồn kho chỉ xem.
public class FrmSanPham : Form, ITrangCoTieuDe
{
    private DataGridView grid=null!;private OTimKiem tim=null!;private TextBox giaTu=null!,giaDen=null!;private ChonMuc dm=null!,thuongHieu=null!,tt=null!,ton=null!;
    private TheDem demBan=null!,demSapHet=null!,demHet=null!,demNgung=null!;
    private DataTable? data;private int anhVersion;
    private readonly Dictionary<string,Image> anh=new();
    private readonly Button nutExcel,nutThem;
    private readonly System.Windows.Forms.Timer hoanTim=new() { Interval=250 };
    private const ChucNang Quyen=ChucNang.SanPhamDanhMucKhuyenMai;
    private readonly BoNhoPhien<int,DataTable> boNho=new(BoNhoPhien<int,int>.ThoiHanMacDinh);
    private string PhamVi=>$"{DbHelper.ConnectionString}|{PhienDangNhap.MaTK}|{PhienDangNhap.VaiTro}|{DbHelper.DauHieuDuLieu}";

    public string? PhuDe => data==null?null:$"{data.Rows.Count} sản phẩm · Tồn kho chỉ xem, nhập hàng qua Phiếu nhập";
    public IReadOnlyList<Control> NutTieuDe => [nutExcel,nutThem];
    public event EventHandler? TieuDeDoi;

    public FrmSanPham()
    {
        nutExcel=ShopTheme.Nut(new Button { Text="Nhập Excel" },ShopTheme.KieuNut.Phu,"");
        nutExcel.Click+=(_,_)=>Chay(()=> { using var form=new FrmNhapSanPhamExcel();form.ShowDialog(this);if(form.DaNhap)Nap(); });
        nutThem=ShopTheme.Nut(new Button { Text="Thêm sản phẩm" },ShopTheme.KieuNut.Chinh,"");
        nutThem.Click+=(_,_)=>Sua(0);
        InitializeComponent();
    }
    private int S(int v)=>LogicalToDeviceUnits(v);

    private void InitializeComponent()
    {
        Text="Sản phẩm";Size=new Size(1200,750);MinimumSize=new Size(900,540);
        AutoScaleMode=AutoScaleMode.Font;BackColor=ShopTheme.Background;Padding=new Padding(S(32),0,S(28),S(16));

        // ---- hàng thẻ đếm ----
        demBan=new TheDem("Đang bán",Color.FromArgb(22,163,74));demSapHet=new TheDem($"Sắp hết (1–{QuyTacBanHang.NguongSapHet})",Color.FromArgb(234,88,12));
        demHet=new TheDem("Hết hàng",Color.FromArgb(220,38,38));demNgung=new TheDem("Ngừng bán",Color.FromArgb(71,85,105));
        var hangDem=new TableLayoutPanel { Dock=DockStyle.Top,Height=S(84),ColumnCount=4,RowCount=1,BackColor=ShopTheme.Background,Padding=new Padding(0,S(4),0,0) };
        for(int i=0;i<4;i++)hangDem.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
        var the=new[]{demBan,demSapHet,demHet,demNgung};
        for(int i=0;i<4;i++) { the[i].Dock=DockStyle.Fill;the[i].Margin=new Padding(i==0?0:S(8),0,i==3?0:S(8),0);hangDem.Controls.Add(the[i],i,0); }
        demBan.Click+=(_,_)=>LocNhanh(tt,1);demNgung.Click+=(_,_)=>LocNhanh(tt,2);
        demHet.Click+=(_,_)=>LocNhanh(ton,1);demSapHet.Click+=(_,_)=>LocNhanh(ton,2);

        // ---- hàng lọc ----
        tim=new OTimKiem("Tìm tên, mã hoặc thương hiệu…") { Width=S(320) };
        tim.Hop.TextChanged+=(_,_)=> { hoanTim.Stop();hoanTim.Start(); };
        tim.Hop.KeyDown+=(_,e)=> { if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;hoanTim.Stop();Loc(); } };
        hoanTim.Tick+=(_,_)=> { hoanTim.Stop();GanBoLoc(); };
        dm=new ChonMuc("Mọi danh mục");thuongHieu=new ChonMuc("Mọi thương hiệu");tt=new ChonMuc("Mọi trạng thái","Đang bán","Ngừng bán");
        ton=new ChonMuc("Mọi mức tồn","Hết hàng",$"Sắp hết (1–{QuyTacBanHang.NguongSapHet})",$"Còn hàng (>{QuyTacBanHang.NguongSapHet})");
        foreach(var c in new[]{dm,thuongHieu,tt,ton})c.DaChon+=(_,_)=>GanBoLoc();
        // khoảng giá bán (đồng): để trống = không giới hạn; chỉ nhận chữ số, tự thêm dấu chấm ngăn nghìn
        giaTu=new TextBox { BorderStyle=BorderStyle.None,PlaceholderText="Giá từ",Width=S(96),BackColor=ShopTheme.Surface,Margin=new Padding(0,S(4),0,0) };
        giaDen=new TextBox { BorderStyle=BorderStyle.None,PlaceholderText="đến",Width=S(96),BackColor=ShopTheme.Surface,Margin=new Padding(0,S(4),0,0) };
        foreach(var o in new[]{giaTu,giaDen})
        {
            o.KeyPress+=(_,e)=> { if(!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))e.Handled=true; };
            o.TextChanged+=(_,_)=> { DinhDangGia(o);hoanTim.Stop();hoanTim.Start(); };
            o.KeyDown+=(_,e)=> { if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;hoanTim.Stop();Loc(); } };
        }
        var khungGia=new KhungO();
        khungGia.Controls.AddRange([giaTu,new Label { Text="–",AutoSize=true,ForeColor=ShopTheme.Muted,BackColor=ShopTheme.Surface,Margin=new Padding(S(4),S(4),S(4),0) },giaDen,new Label { Text="đ",AutoSize=true,ForeColor=ShopTheme.Muted,BackColor=ShopTheme.Surface,Margin=new Padding(S(2),S(4),0,0) }]);
        var boLoc=ShopTheme.Nut(new Button { Text="Bỏ lọc" },ShopTheme.KieuNut.Nhat,"");
        boLoc.Click+=(_,_)=>BoLoc();
        var taiLai=ShopTheme.Nut(new Button { Text="Tải lại" },ShopTheme.KieuNut.Nhat,"");
        taiLai.Click+=(_,_)=>Chay(Nap);
        var thanhLoc=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,WrapContents=true,BackColor=ShopTheme.Background,Padding=new Padding(0,S(18),0,S(12)) };
        foreach(Control c in new Control[]{tim,dm,thuongHieu,tt,ton,khungGia,boLoc,taiLai}) { c.Margin=new Padding(0,0,S(10),S(6));thanhLoc.Controls.Add(c); }
        thanhLoc.Resize+=(_,_)=>
        {
            int khac=new Control[]{dm,thuongHieu,tt,ton,khungGia,boLoc,taiLai}.Sum(c=>c.Width+c.Margin.Horizontal)+tim.Margin.Horizontal;
            tim.Width=Math.Clamp(thanhLoc.ClientSize.Width-khac-S(4),S(190),S(420));
        };

        // ---- bảng ----
        var theBang=new TheTrang { Dock=DockStyle.Fill,Padding=new Padding(1,S(6),1,S(6)) };
        grid=Sv4Ui.Luoi();
        grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;grid.ScrollBars=ScrollBars.Vertical;
        grid.ColumnHeadersDefaultCellStyle.BackColor=ShopTheme.Surface;grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=ShopTheme.Surface;
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name="Sua",HeaderText="",AutoSizeMode=DataGridViewAutoSizeColumnMode.None,Width=S(44),ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name="Them",HeaderText="",AutoSizeMode=DataGridViewAutoSizeColumnMode.None,Width=S(48),ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable });
        grid.DataBindingComplete+=(_,_)=>DinhDangCot();
        grid.CellPainting+=VeO;
        grid.CellClick+=(_,e)=>BamO(e.RowIndex,e.ColumnIndex);
        grid.CellDoubleClick+=(_,e)=> { if(e.RowIndex>=0 && grid.Columns[e.ColumnIndex].Name is not ("Sua" or "Them") && MaCua(e.RowIndex) is int ma)Sua(ma); };
        grid.CellMouseEnter+=(_,e)=>grid.Cursor=e.RowIndex>=0 && e.ColumnIndex>=0 && grid.Columns[e.ColumnIndex].Name is "Sua" or "Them"?Cursors.Hand:Cursors.Default;
        grid.CellToolTipTextNeeded+=(_,e)=> { if(e.RowIndex>=0 && e.ColumnIndex>=0)e.ToolTipText=grid.Columns[e.ColumnIndex].Name switch { "Sua"=>"Sửa sản phẩm","Them"=>"Thao tác khác",_=>e.ToolTipText }; };
        grid.KeyDown+=(_,e)=> { if(e.KeyCode==Keys.Enter && Sv4Ui.MaDong(grid,"MaSP") is int ma) { e.Handled=true;Sua(ma); } };
        theBang.Controls.Add(grid);

        Controls.Add(theBang);Controls.Add(thanhLoc);Controls.Add(hangDem);
        ShopTheme.Apply(this);
        FormClosed+=(_,_)=> { hoanTim.Dispose();XoaAnh(); };
    }

    protected override void OnLoad(EventArgs e)
    { base.OnLoad(e);if(DesignMode || !QuyenForm.KiemTraKhiMo(this,Quyen))return;Chay(Nap); }
    private void Chay(Action a)=>Sv4Ui.Chay(this,Quyen,a);

    // SV4: bộ lọc dùng LINQ, tránh ghép biểu thức DataView từ chuỗi người dùng.
    private async void Nap()
    {
        boNho.Xoa();var scope=PhamVi;
        await ShopTheme.Load(this,()=>boNho.Lay(0,scope,()=>new SanPhamRepository().LayDanhSachHienThi()),rows=>
        {
            data=rows;
            dm.DatMuc(["Mọi danh mục",..data.AsEnumerable().Select(r=>r.Field<string>("TenDanhMuc")!).Distinct().Order()],dm.TenChon);
            thuongHieu.DatMuc(["Mọi thương hiệu",..data.AsEnumerable().Select(r=>r.Field<string?>("ThuongHieu")??"").Distinct().Order()],thuongHieu.TenChon);
            DemTrangThai();GanBoLoc();NapAnh();TieuDeDoi?.Invoke(this,EventArgs.Empty);
        },rows=>rows.Rows.Count==0);
    }
    // Kiểm tra lại bộ nhớ phiên (dữ liệu đổi ở nơi khác thì nạp lại) rồi lọc; Enter trong ô tìm kiếm gọi hàm này
    private async void Loc()
    {
        hoanTim.Stop();if(data==null)return;
        var scope=PhamVi;var cu=data;
        await ShopTheme.Load(this,()=>boNho.Lay(0,scope,()=>new SanPhamRepository().LayDanhSachHienThi()),rows=>
        { data=rows;GanBoLoc();if(!ReferenceEquals(cu,rows)) { DemTrangThai();NapAnh();TieuDeDoi?.Invoke(this,EventArgs.Empty); } });
    }
    private void GanBoLoc()
    {
        if(data==null)return;
        var view=data.Clone();var keyword=tim.Hop.Text.Trim();int nguong=QuyTacBanHang.NguongSapHet;decimal? tu=DocGia(giaTu),den=DocGia(giaDen);
        foreach(var r in data.AsEnumerable().Where(r=>
            (keyword.Length==0 || $"{r["MaSP"]} {r["TenSP"]} {r["ThuongHieu"]}".Contains(keyword,StringComparison.CurrentCultureIgnoreCase)) &&
            (dm.Chon<=0 || r.Field<string>("TenDanhMuc")==dm.TenChon) &&
            (thuongHieu.Chon<=0 || (r.Field<string?>("ThuongHieu")??"")==thuongHieu.TenChon) &&
            (tt.Chon<=0 || r.Field<string>("TrangThai")==tt.TenChon) &&
            (ton.Chon==0 || ton.Chon==1 && r.Field<int>("SoLuongTon")==0 ||
             ton.Chon==2 && r.Field<int>("SoLuongTon") is >0 and var n && n<=nguong ||
             ton.Chon==3 && r.Field<int>("SoLuongTon")>nguong) &&
            TrongKhoangGia(r.Field<decimal>("DonGiaBan"),tu,den))) view.ImportRow(r);
        grid.DataSource=view;DinhDangCot();
        demBan.DangChon=tt.Chon==1;demNgung.DangChon=tt.Chon==2;demHet.DangChon=ton.Chon==1;demSapHet.DangChon=ton.Chon==2;
    }
    // Giá trong ô lọc: bỏ dấu chấm ngăn nghìn; trống hoặc sai = không giới hạn
    internal static decimal? DocGia(string? s)
    {
        var so=new string((s??"").Where(char.IsDigit).ToArray());
        return so.Length==0 || so.Length>18?null:decimal.Parse(so);
    }
    private static decimal? DocGia(TextBox o)=>DocGia(o.Text);
    internal static bool TrongKhoangGia(decimal gia,decimal? tu,decimal? den)
    {
        if(tu is decimal a && den is decimal b && a>b)(tu,den)=(b,a);   // nhập ngược "từ" lớn hơn "đến" thì tự đảo lại
        return (tu==null || gia>=tu) && (den==null || gia<=den);
    }
    private bool dangDinhDang;
    private void DinhDangGia(TextBox o)
    {
        if(dangDinhDang)return;
        var gia=DocGia(o.Text);var moi=gia==null?"":gia.Value.ToString("#,##0",System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
        if(moi==o.Text)return;
        dangDinhDang=true;int sauCon=o.Text.Length-o.SelectionStart;o.Text=moi;o.SelectionStart=Math.Max(0,moi.Length-sauCon);dangDinhDang=false;
    }
    // Bỏ mọi điều kiện lọc, hiện lại toàn bộ sản phẩm
    private void BoLoc()
    {
        hoanTim.Stop();tim.Hop.Clear();giaTu.Clear();giaDen.Clear();
        foreach(var o in new[]{dm,thuongHieu,tt,ton})o.DatMuc(o.Muc,o.Muc[0]);
        hoanTim.Stop();GanBoLoc();
    }    private void DemTrangThai()
    {
        if(data==null)return;var rows=data.AsEnumerable().ToArray();
        demBan.So=rows.Count(r=>r.Field<string>("TrangThai")=="Đang bán");demNgung.So=rows.Count(r=>r.Field<string>("TrangThai")=="Ngừng bán");
        demHet.So=rows.Count(r=>r.Field<int>("SoLuongTon")==0);demSapHet.So=rows.Count(r=>r.Field<int>("SoLuongTon") is >0 and var n && n<=QuyTacBanHang.NguongSapHet);
    }
    // Bấm thẻ đếm: bật bộ lọc tương ứng, bấm lại để bỏ
    private void LocNhanh(ChonMuc o,int muc)
    {
        if(o==tt)ton.DatMuc(ton.Muc,ton.Muc[0]);else tt.DatMuc(tt.Muc,tt.Muc[0]);
        if(o.Chon==muc)o.Chon=0;else o.Chon=muc;
        GanBoLoc();
    }

    private void DinhDangCot()
    {
        if(!grid.Columns.Contains("TenSP"))return;
        var hien=new Dictionary<string,(string Ten,int TrongSo)> { ["TenSP"]=("Sản phẩm",260),["TenDanhMuc"]=("Danh mục",110),["ThuongHieu"]=("Thương hiệu",120),
            ["DonGiaBan"]=("Giá bán",110),["SoLuongTon"]=("Tồn kho",110),["TrangThai"]=("Trạng thái",120) };
        int thuTu=0;
        foreach(var ten in hien.Keys)grid.Columns[ten]!.DisplayIndex=thuTu++;
        grid.Columns["Sua"]!.DisplayIndex=grid.Columns.Count-2;grid.Columns["Them"]!.DisplayIndex=grid.Columns.Count-1;
        foreach(DataGridViewColumn c in grid.Columns)
        {
            if(c.Name is "Sua" or "Them") { c.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;c.Width=c.MinimumWidth=S(c.Name=="Sua"?44:40);c.Resizable=DataGridViewTriState.False;continue; }
            if(!hien.TryGetValue(c.Name,out var h)) { c.Visible=false;continue; }
            c.HeaderText=h.Ten;c.FillWeight=h.TrongSo;c.MinimumWidth=c.Name=="TenSP"?S(220):c.Name=="ThuongHieu"?S(112):S(96);c.SortMode=DataGridViewColumnSortMode.Automatic;
            c.HeaderCell.Style.WrapMode=DataGridViewTriState.False;
            c.HeaderCell.Style.Alignment=c.Name=="DonGiaBan"?DataGridViewContentAlignment.MiddleRight:DataGridViewContentAlignment.MiddleLeft;
            c.HeaderCell.Style.Padding=c.Name=="TenSP"?new Padding(S(18),0,0,0):c.Name=="DonGiaBan"?new Padding(0,0,S(12),0):Padding.Empty;
        }
        grid.Columns["DonGiaBan"]!.DefaultCellStyle.Format="#,##0 'đ'";
        grid.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;grid.RowTemplate.Height=S(64);
        foreach(DataGridViewRow r in grid.Rows)r.Height=S(64);
    }

    private int? MaCua(int row)=>row>=0 && row<grid.Rows.Count && grid.Rows[row].DataBoundItem is DataRowView v?v.Row.Field<int>("MaSP"):null;

    private void BamO(int row,int col)
    {
        if(row<0 || col<0 || MaCua(row) is not int ma)return;
        var ten=grid.Columns[col].Name;
        if(ten=="Sua")Sua(ma);
        else if(ten=="Them")
        {
            var v=(DataRowView)grid.Rows[row].DataBoundItem;bool ngung=v.Row.Field<string>("TrangThai")=="Ngừng bán";
            var menu=new ContextMenuStrip { Font=ShopTheme.Face("Segoe UI",10f) };
            menu.Items.Add("Sửa sản phẩm",null,(_,_)=>Sua(ma));
            var mucNgung=new ToolStripMenuItem(ngung?"Đã ngừng bán":"Ngừng bán") { Enabled=!ngung,ForeColor=ngung?ShopTheme.Muted:ShopTheme.Danger };
            mucNgung.Click+=(_,_)=>Chay(()=>Ngung(ma));menu.Items.Add(mucNgung);
            menu.Closed+=(_,_)=>BeginInvoke(menu.Dispose);
            var o=grid.GetCellDisplayRectangle(col,row,false);
            menu.Show(grid,new Point(o.Right-menu.PreferredSize.Width,o.Bottom-S(10)));
        }
    }

    // TV1: vẽ ô theo bản thiết kế
    private void VeO(object? sender,DataGridViewCellPaintingEventArgs e)
    {
        if(e.RowIndex<0 || e.ColumnIndex<0 || e.Graphics==null)return;
        var col=grid.Columns[e.ColumnIndex].Name;
        if(col is not ("TenSP" or "DonGiaBan" or "SoLuongTon" or "Sua" or "Them"))return;
        if(grid.Rows[e.RowIndex].DataBoundItem is not DataRowView v)return;
        var r=v.Row;var t=ShopTheme.Current;var g=e.Graphics;var cb=e.CellBounds;bool sel=(e.State&DataGridViewElementStates.Selected)!=0;
        e.PaintBackground(cb,sel);g.SmoothingMode=SmoothingMode.AntiAlias;
        var flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        switch(col)
        {
            case "TenSP":
            {
                if(sel) { using var b=new SolidBrush(t.Accent);g.FillRectangle(b,cb.X,cb.Y,S(3),cb.Height); }
                int o=S(42);var o2=new Rectangle(cb.X+S(18),cb.Y+(cb.Height-o)/2,o,o);int ma=r.Field<int>("MaSP");
                if(r["HinhAnh"] is string k && anh.TryGetValue(k,out var img))
                {
                    using var path=ShopTheme.BoGoc(o2,S(8));var old=g.Clip;g.SetClip(path,CombineMode.Intersect);
                    float z=Math.Max((float)o2.Width/img.Width,(float)o2.Height/img.Height);int w=(int)(img.Width*z),h=(int)(img.Height*z);
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(img,o2.X+(o2.Width-w)/2,o2.Y+(o2.Height-h)/2,w,h);g.Clip=old;
                    using var p=new Pen(t.Line);g.DrawPath(p,path);
                }
                else VeChung.AnhGiuCho(g,o2,ma,S(8));
                var f1=ShopTheme.Face("Segoe UI Semibold",10.5f);var f2=ShopTheme.Face("Segoe UI",9.5f);
                int x=o2.Right+S(14),w2=cb.Right-x-S(8),y=cb.Y+(cb.Height-LuoiTrang.CaoChu(g, f1)-LuoiTrang.CaoChu(g, f2)-S(2))/2;
                TextRenderer.DrawText(g,r.Field<string>("TenSP"),f1,new Rectangle(x,y,w2,LuoiTrang.CaoChu(g, f1)),t.Ink,flags);
                TextRenderer.DrawText(g,$"Mã SP {ma} · {r["DonViTinh"]}",f2,new Rectangle(x,y+LuoiTrang.CaoChu(g, f1)+S(2),w2,LuoiTrang.CaoChu(g, f2)),t.Muted,flags);
                break;
            }
            case "DonGiaBan":
                TextRenderer.DrawText(g,DinhDang.Tien(r["DonGiaBan"]),ShopTheme.Face("Segoe UI Semibold",10.5f),new Rectangle(cb.X+S(8),cb.Y,cb.Width-S(20),cb.Height),t.Ink,
                    flags|TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
                break;
            case "SoLuongTon":
            {
                int so=r.Field<int>("SoLuongTon");var f=ShopTheme.Face("Segoe UI Semibold",10.5f);
                var mau=so==0?t.Danger:so<=QuyTacBanHang.NguongSapHet?Color.FromArgb(234,88,12):Color.FromArgb(22,163,74);
                int x=cb.X+S(10),bw=Math.Min(cb.Width-S(24),S(96)),bh=S(5),y=cb.Y+(cb.Height-f.Height-S(6)-bh)/2;
                TextRenderer.DrawText(g,so.ToString("N0"),f,new Rectangle(x,y,cb.Width-S(20),f.Height),so==0?t.Danger:t.Ink,flags);
                var nen=new Rectangle(x,y+f.Height+S(6),bw,bh);
                using(var p=ShopTheme.BoGoc(nen,bh/2))using(var b=new SolidBrush(Color.FromArgb(238,241,246)))g.FillPath(b,p);
                int day=so<=0?0:Math.Max(bh,(int)(bw*Math.Min(1.0,so/100.0)));
                if(day>0) { using var p=ShopTheme.BoGoc(new Rectangle(x,nen.Y,day,bh),bh/2);using var b=new SolidBrush(mau);g.FillPath(b,p); }
                break;
            }
            case "Sua":
                TextRenderer.DrawText(g,"",ShopTheme.IconFace(11.5f),cb,t.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                break;
            case "Them":
            {
                int d=Math.Max(3,S(4)),cx=cb.X+cb.Width/2-d/2-S(4),cy=cb.Y+(cb.Height-d)/2;
                using var b=new SolidBrush(t.Muted);
                for(int i=-1;i<=1;i++)g.FillEllipse(b,cx,cy+i*S(6),d,d);
                break;
            }
        }
        using(var line=new Pen(t.Line))g.DrawLine(line,cb.X,cb.Bottom-1,cb.Right,cb.Bottom-1);
        e.Handled=true;
    }

    // Ảnh thu nhỏ cho cột "Sản phẩm": đọc nền từ kho ảnh chung, ảnh lỗi/thiếu dùng ô giữ chỗ
    private async void NapAnh()
    {
        if(data==null)return;
        var version=++anhVersion;
        var khoa=data.AsEnumerable().Select(r=>r.Field<string?>("HinhAnh")).Where(k=>!string.IsNullOrWhiteSpace(k)).Distinct().Where(k=>!anh.ContainsKey(k!)).ToArray();
        if(khoa.Length==0)return;int canh=S(96);
        var ketQua=await Task.Run(()=>
        {
            var list=new List<(string,Image)>();
            foreach(var k in khoa)
            {
                try
                {
                    var path=KhoAnhSanPham.DuongDanDayDu(k);if(path==null || !File.Exists(path))continue;
                    using var goc=AnhSanPham.Doc(path);
                    float z=Math.Min(1f,Math.Max((float)canh/goc.Width,(float)canh/goc.Height));
                    var nho=new Bitmap(goc,Math.Max(1,(int)(goc.Width*z)),Math.Max(1,(int)(goc.Height*z)));list.Add((k!,nho));
                }
                catch(Exception ex) when(ex is ArgumentException or IOException or OutOfMemoryException or UnauthorizedAccessException) { /* ảnh hỏng không ẩn thông tin sản phẩm */ }
            }
            return list;
        });
        if(IsDisposed || version!=anhVersion) { foreach(var(_,i) in ketQua)i.Dispose();return; }
        foreach(var(k,i) in ketQua) { if(anh.TryGetValue(k,out var cu))cu.Dispose();anh[k]=i; }
        grid.Invalidate();
    }
    private void XoaAnh() { foreach(var i in anh.Values)i.Dispose();anh.Clear(); }

    private void Sua(int ma)
    {
        Chay(()=> { using var f=new FrmSanPhamSua { MaSanPham=ma };if(f.ShowDialog(this)==DialogResult.OK) { XoaAnh();Nap(); } });
    }
    private async void GhiNgung(int ma)
    {
        var success=await ShopTheme.Load(this,()=> { new SanPhamRepository().NgungBan(ma);return true; },_=>{});
        if(success)Nap();
    }
    private void Ngung(int ma)
    {
        if(!Sv4Ui.XacNhan(this,"Ngừng bán sản phẩm này? Lịch sử giao dịch được giữ lại."))return;
        GhiNgung(ma);
    }
}
