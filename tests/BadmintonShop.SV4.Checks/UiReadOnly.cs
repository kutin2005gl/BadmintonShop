using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Xml.Linq;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;
using Microsoft.Data.SqlClient;

internal static partial class Program
{
    // This mode only reads the configured store. It never submits save/payment/status actions.
    // TV1: kiểm tra giao diện bằng phiên đọc, không gửi thao tác lưu hay đổi trạng thái.
    private static void UiReadOnly(bool useCurrentDatabase=false)
    {
        var connection = useCurrentDatabase?DbHelper.ConnectionString:Environment.GetEnvironmentVariable("ConnectionStrings__BadmintonShop")
            ?? XDocument.Load(Path.Combine(root,"BadmintonShop.Desktop/App.config")).Descendants("add")
                .Single(x => (string?)x.Attribute("name") == "BadmintonShop").Attribute("connectionString")!.Value;
        var builder = new SqlConnectionStringBuilder(connection) { ConnectTimeout = 5 };
        DbHelper.ConnectionString = builder.ConnectionString;
        // Chỉ bỏ qua test GUI khi chính kết nối SQL hỏng, không phụ thuộc lỗi của test khác chạy trước
        var failedBefore = failed;
        Test("GUI read-only SQL connection", () => { using var c = DbHelper.TaoKetNoi(); c.Open(); });
        if (failed > failedBefore) return;
        PhienDangNhap.BatDau(1,1,"ui-readonly","Kiểm tra giao diện",VaiTro.Admin);
        using var main = new FrmMain();
        main.WindowState = FormWindowState.Normal; main.Size = new Size(1366, 768); main.Show(); Pump(main);
        var screens = new[] { ("Tổng quan",typeof(FrmTongQuan)),("Sản phẩm",typeof(FrmSanPham)),("Danh mục",typeof(FrmDanhMuc)),("Đơn hàng",typeof(FrmDonHang)),("Bán tại quầy",typeof(FrmPOS)),("Thống kê",typeof(FrmThongKe)) };
        foreach (var (title,type) in screens) Test("GUI open/read " + title, () =>
        {
            ClickNav(NavLink(main, title)); Pump(main);
            var page = Controls(main).OfType<Form>().Single(f => f.GetType()==type);
            True(page.Visible);
            var error=Controls(page).OfType<Label>().FirstOrDefault(l => l.Text.StartsWith("Lỗi:"));
            if(error!=null) throw new Exception(error.Text);
            foreach (var size in new[] { new Size(1366,768),new Size(1920,1080) })
            {
                main.Size=size;Application.DoEvents();
                // Record the size Windows actually permits; never label a capped bitmap as 1920x1080.
                if(main.Size!=size)Ghi($"LIMIT {type.Name}: requested {size.Width}x{size.Height}, actual {main.Width}x{main.Height}; target size UNVERIFIED");
                File.AppendAllText(Path.Combine(output,"render-sizes.tsv"),$"{type.Name}\t{size.Width}x{size.Height}\t{main.Width}x{main.Height}\n");
                using var bitmap=new Bitmap(main.Width,main.Height);main.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                bitmap.Save(Path.Combine(output,$"{type.Name}-{main.Width}x{main.Height}.png"));
            }
            main.Size=new Size(1366,768);
        });
        Test("GUI single instance / POS cart survives navigation",()=>
        {
            Control Link(string name)=>NavLink(main,name);
            ClickNav(Link("Bán tại quầy"));Pump(main);
            var pos=Controls(main).OfType<FrmPOS>().Single();
            // Màn POS mới: sản phẩm là thẻ (ThePOS, Tag = MaSP), bấm thẻ = thêm 1 vào giỏ; giỏ vẫn là lưới BindingList<DongPOS>
            var card=Controls(pos).Where(c=>c.GetType().Name=="ThePOS" && c.Visible).FirstOrDefault(c=>(c.GetType().GetProperty("SanPham")!.GetValue(c) as BadmintonShop.Core.Models.SanPham)!.SoLuongTon>0);
            if(card==null) { Ghi("POS cart check skipped: no products with stock.");return; }
            ClickNav(card);Pump(main);
            var cart=(BindingList<DongPOS>)Controls(pos).OfType<DataGridView>().Single(g=>g.DataSource is BindingList<DongPOS>).DataSource!;
            Eq(1,cart.Count);ClickNav(Link("Sản phẩm"));ClickNav(Link("Bán tại quầy"));Eq(1,cart.Count);
            Eq(1,Controls(main).OfType<FrmPOS>().Count());
            typeof(FrmPOS).GetMethod("Bo",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(pos,null);Pump(main);Eq(0,cart.Count);
        });
        Test("GUI category draft survives navigation",()=>
        {
            var link=NavLink(main,"Danh mục");ClickNav(link);Pump(main);
            var category=Controls(main).OfType<FrmDanhMuc>().Single();
            var name=Controls(category).OfType<TextBox>().Single(t=>t.MaxLength==100);
            var previous=name.Text;name.Text="Bản nháp kiểm tra - không lưu";
            ClickNav(NavLink(main,"Tổng quan"));ClickNav(link);
            Eq("Bản nháp kiểm tra - không lưu",name.Text);name.Text=previous;
        });
        Test("GUI product editor read-only",()=>
        {
            using var editor=new FrmSanPhamSua();editor.Show();Pump(editor);
            True(!Controls(editor).OfType<Label>().Any(l=>l.Text.StartsWith("Lỗi:")));
            using var bmp=new Bitmap(editor.Width,editor.Height);editor.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
            bmp.Save(Path.Combine(output,"FrmSanPhamSua.png"));editor.Close();
        });
        Test("GUI DSK-10 new promotion layout at 100/125/150 percent", KiemBoCucTaoKhuyenMai);
        Test("GUI manager sidebar permissions",()=>
        {
            PhienDangNhap.BatDau(1,1,"ui-manager","Kiểm tra quản lý",VaiTro.QuanLy);
            using var manager=new FrmMain();manager.WindowState=FormWindowState.Normal;manager.Show();Pump(manager);
            var buttons=NavTexts(manager);
            foreach(var name in new[]{"Sản phẩm","Danh mục","Đơn hàng","Bán tại quầy","Thống kê","Phiếu nhập"})True(buttons.Any(t=>t.EndsWith(name)));
            True(!buttons.Any(t=>t.EndsWith("Nhân viên & tài khoản") || t.EndsWith("Sao lưu & phục hồi")));
            manager.Close();PhienDangNhap.BatDau(1,1,"ui-readonly","Kiểm tra giao diện",VaiTro.Admin);
        });
        // Font/layout scaling is a simulation; actual per-monitor DPI still requires a Windows setting check.
        Test("GUI simulated scale 125/150 percent",()=>
        {
            foreach(float factor in new[]{1.25f,1.5f})
            {
                main.Scale(new SizeF(factor,factor));main.Size=new Size(1366,768);Application.DoEvents();
                using var bmp=new Bitmap(main.Width,main.Height);main.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                bmp.Save(Path.Combine(output,$"Scale-simulation-{factor:0.00}.png"));
                main.Scale(new SizeF(1/factor,1/factor));
            }
        });
        main.Close();KetThucPhienTest();
        Test("GUI employee sidebar permissions",()=>
        {
            PhienDangNhap.BatDau(1,1,"ui-readonly","Kiểm tra phân quyền",VaiTro.NhanVien);
            using var employee=new FrmMain();employee.WindowState=FormWindowState.Normal;employee.Show();Pump(employee);
            var buttons=NavTexts(employee);
            True(buttons.Any(t=>t.EndsWith("Bán tại quầy")));True(buttons.Any(t=>t.EndsWith("Đơn hàng")));
            True(!buttons.Any(t=>t.EndsWith("Sản phẩm") || t.EndsWith("Thống kê") || t.EndsWith("Nhân viên & tài khoản")));
            employee.Close();KetThucPhienTest();
        });
    }
    // TV1: mở luồng tạo chương trình bằng nút thật và chụp từng trạng thái ở mỗi hệ số scale.
    private static void KiemBoCucTaoKhuyenMai()
    {
        int soViPham = 0;
        foreach (float factor in new[] { 1f, 1.25f, 1.5f })
        {
            using var main = new FrmMain { WindowState = FormWindowState.Normal, Size = new Size(1366, 768) };
            main.Show();
            Pump(main);
            ClickNav(NavLink(main, "Khuyến mãi"));
            Pump(main);
            var form = Controls(main).OfType<FrmKhuyenMai>().Single();
            True(form.Visible);
            var tabs = Controls(form).OfType<TabControl>().Single();
            if (tabs.TabCount > 1) tabs.SelectedIndex = tabs.TabCount - 1;
            var tao = form.NutTieuDe.OfType<Button>().Single(b => b.Text == "Tạo chương trình");
            True(tao.Visible && tao.Enabled);
            tao.PerformClick();
            Pump(main);
            True(Controls(form).OfType<Label>().Any(l => l.Visible && l.Text == "Chương trình mới"));
            Eq("", Controls(form).OfType<TextBox>().Single(t => t.AccessibleName == "Tên chương trình").Text);
            if (tabs.TabCount > 0) Eq(0, tabs.SelectedIndex);

            main.Scale(new SizeF(factor, factor));
            main.Size = new Size(1366, 768);
            Pump(main);
            var tenAnh = "DSK10-KhuyenMai-" + factor.ToString("0.00", CultureInfo.InvariantCulture);
            Ghi($"DSK-10 {tenAnh} | cửa sổ {main.Width}x{main.Height}, form {form.Width}x{form.Height}");
            soViPham += KiemVaChupBoCucKhuyenMai(form, tenAnh);
            foreach (TabPage tab in tabs.TabPages)
            {
                tabs.SelectedTab = tab;
                Pump(main);
                True(tab.Visible);
                soViPham += KiemVaChupBoCucKhuyenMai(form, $"{tenAnh}-{tab.Name}");
            }
            main.Close();
        }

        Eq(0, soViPham);
    }

    // TV1: ghi lỗi bố cục và lưu ảnh toàn form với nội dung của tab đang chọn.
    private static int KiemVaChupBoCucKhuyenMai(FrmKhuyenMai form, string tenAnh)
    {
        var viPham = new List<string>();
        KiemCayBoCuc(form, tenAnh, viPham);
        foreach (var loi in viPham) Ghi("DSK-10 " + loi);
        using var bmp = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bmp, new Rectangle(Point.Empty, bmp.Size));
        bmp.Save(Path.Combine(output, tenAnh + ".png"));
        return viPham.Count;
    }

    // TV1: kiểm tra giao nhau giữa các control anh em, chữ bị cắt và biên client theo từng cấp cha.
    private static void KiemCayBoCuc(Control cha, string duongDan, List<string> viPham)
    {
        var con = cha.Controls.Cast<Control>().Where(c => c.Visible &&
            (c is not TabPage tab || cha is not TabControl tabs || tabs.SelectedTab == tab)).ToArray();
        for (var i = 0; i < con.Length; i++)
        {
            var c = con[i];
            var ten = $"{duongDan}/{MoTaControlBoCuc(c)}";
            for (var j = i + 1; j < con.Length; j++)
            {
                var giao = Rectangle.Intersect(c.Bounds, con[j].Bounds);
                if (giao.Width > 0 && giao.Height > 0)
                    viPham.Add($"Giao nhau | {ten} {c.Bounds} và {MoTaControlBoCuc(con[j])} {con[j].Bounds} | vùng giao {giao}");
            }

            if (cha is not ScrollableControl { AutoScroll: true } && !cha.ClientRectangle.Contains(c.Bounds))
                viPham.Add($"Ngoài client | {ten} {c.Bounds} | client cha {cha.ClientRectangle}");

            if (c is Label or TextBox or Button)
            {
                // Nhãn mô tả có giới hạn chiều rộng và xuống dòng theo bề rộng hiện tại.
                var can = c is Label { AutoSize: true, MaximumSize.Width: > 0 }
                    ? c.GetPreferredSize(new Size(c.Width, 0))
                    : c.PreferredSize;
                if (can.Width > c.Width + 2 || can.Height > c.Height + 2)
                    viPham.Add($"Cắt chữ | {ten} | cần {can.Width}x{can.Height}, thực tế {c.Width}x{c.Height}");
            }

            KiemCayBoCuc(c, ten, viPham);
        }
    }

    // TV1: định danh control trong log bằng vị trí và nhãn để tìm được cả control không có Name.
    private static string MoTaControlBoCuc(Control c)
    {
        var nhan = new[] { c.Name, c.AccessibleName, c.Text }.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
        return $"{c.GetType().Name}[{c.Parent?.Controls.GetChildIndex(c)}] '{nhan}'";
    }

    // TV1: xác nhận bộ kiểm tra bắt đủ ba loại lỗi và bỏ qua phần tử ẩn hoặc vùng có cuộn.
    private static void KiemQuyTacBoCucKhuyenMai()
    {
        using var cha = new Panel { Size = new Size(240, 140) };
        using var khung = new Panel { Bounds = new Rectangle(10, 10, 100, 50) };
        using var nhan = new Label { Text = "Khuyến mãi", Bounds = new Rectangle(0, 0, 5, 5) };
        using var canh = new Panel { Bounds = new Rectangle(110, 12, 60, 30) };
        using var an = new Panel { Bounds = khung.Bounds, Visible = false };
        using var cuon = new Panel { AutoScroll = true, Bounds = new Rectangle(10, 80, 100, 40) };
        using var conCuon = new Panel { Bounds = new Rectangle(0, 0, 100, 80) };
        cha.Controls.AddRange([khung, canh, an, cuon]);
        khung.Controls.Add(nhan);
        cuon.Controls.Add(conCuon);
        var viPham = new List<string>();

        KiemCayBoCuc(cha, "unit", viPham);
        Eq(1, viPham.Count);
        True(viPham[0].StartsWith("Cắt chữ", StringComparison.Ordinal));

        nhan.Size = nhan.PreferredSize;
        canh.Bounds = new Rectangle(100, 12, 150, 30);
        viPham.Clear();
        KiemCayBoCuc(cha, "unit", viPham);
        Eq(2, viPham.Count);
        True(viPham.Any(s => s.StartsWith("Giao nhau", StringComparison.Ordinal)));
        True(viPham.Any(s => s.StartsWith("Ngoài client", StringComparison.Ordinal)));
    }

    // TV1: lấy các nút điều hướng thanh bên (NavButton là lớp internal của Desktop nên nhận theo tên kiểu)
    private static IEnumerable<Control> NavButtons(Form main) => Controls(main).Where(c => c.GetType().Name == "NavButton");
    // TV1: tìm đúng một nút điều hướng theo chữ hiển thị
    private static Control NavLink(Form main, string title) => NavButtons(main).Single(b => b.Text.Trim().EndsWith(title));
    // TV1: liệt kê chữ của mọi nút điều hướng để kiểm tra phân quyền
    private static List<string> NavTexts(Form main) => NavButtons(main).Select(b => b.Text.Trim()).ToList();
    // TV1: bấm nút điều hướng qua OnClick vì NavButton không có PerformClick
    private static void ClickNav(Control button) =>
        typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(button, [EventArgs.Empty]);
    private static void Pump(Form main)
    {
        var until=DateTime.UtcNow.AddSeconds(40);
        var theme=typeof(FrmMain).Assembly.GetType("BadmintonShop.Desktop.ShopTheme")!;
        var busy=theme.GetMethod("IsBusy",BindingFlags.Public|BindingFlags.Static)!;
        do
        {
            Application.DoEvents();Thread.Sleep(25);
            if(!Controls(main).OfType<Form>().Append(main).Any(f=>(bool)busy.Invoke(null,[f])!))
            { Application.DoEvents();Thread.Sleep(150);Application.DoEvents();if(!Controls(main).OfType<Form>().Append(main).Any(f=>(bool)busy.Invoke(null,[f])!))return; }
        }while(DateTime.UtcNow<until);
        throw new TimeoutException("UI load exceeded 40 seconds.");
    }
}
