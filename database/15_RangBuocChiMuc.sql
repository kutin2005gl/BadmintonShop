/* P2 / DB-02, DB-05, DB-06, DB-07: bao ve so sach + rang buoc + chi muc + duy nhat cho CSDL hien co.
   Chay sau 01..14 (can 04 cho TienKhachDua, 07 cho DanhGiaSanPham). Chay lai nhieu lan van an toan, khong xoa/sua du lieu.
   Moi rang buoc/chi muc chi them khi chua co (IF NOT EXISTS). Rang buoc CHECK / UNIQUE duoc KIEM du lieu hien co truoc:
   neu co dong vi pham thi script DUNG (THROW) va in danh sach, khong tu sua du lieu - sua tay roi chay lai.
   - DB-02: them trigger chan sua/xoa chi tiet hoa don / phieu nhap, chan xoa hoa don / phieu nhap; chan them chi tiet vao don da huy.
   - DB-05: CHECK SanPham.TrangThai, HoaDon.LoaiBan / HinhThucTT / TongTien / TienKhachDua, PhieuNhap.TongTien.
   - DB-06: chi muc cho cot khoa ngoai.
   - DB-07: UNIQUE email nhan vien (loc NULL), CHECK dinh dang email khach, UNIQUE (MaKH, MaSP) danh gia. */
USE BadmintonShop;
GO

-- ===== DB-02: trigger =====
CREATE OR ALTER TRIGGER trg_CTHD_GiamTon ON ChiTietHoaDon
AFTER INSERT AS
BEGIN
    SET NOCOUNT ON;

    -- DB-02: don da huy da hoan kho, them chi tiet vao nua se tru ton ma khong bao gio duoc hoan lai
    IF EXISTS (SELECT 1 FROM inserted i JOIN HoaDon h ON h.MaHD = i.MaHD WHERE h.TrangThai = N'Đã hủy')
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 51020, N'Không thể thêm chi tiết vào hóa đơn đã hủy.', 1;
    END

    -- Gop theo MaSP: 1 lenh INSERT nhieu dong cung MaSP (nhieu hoa don) phai tru du tat ca
    IF EXISTS (SELECT 1 FROM (SELECT MaSP, SUM(SoLuong) AS SL FROM inserted GROUP BY MaSP) x
               JOIN SanPham sp ON sp.MaSP = x.MaSP
               WHERE sp.SoLuongTon < x.SL)
    BEGIN
        RAISERROR (N'San pham khong du ton kho.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END

    UPDATE sp SET sp.SoLuongTon = sp.SoLuongTon - x.SL
    FROM SanPham sp
    JOIN (SELECT MaSP, SUM(SoLuong) AS SL FROM inserted GROUP BY MaSP) x ON x.MaSP = sp.MaSP;

    UPDATE hd SET hd.TongTien =
        CASE WHEN x.Tong - hd.TienGiamGia < 0 THEN 0 ELSE x.Tong - hd.TienGiamGia END
    FROM HoaDon hd
    JOIN (SELECT MaHD, SUM(ThanhTien) AS Tong FROM ChiTietHoaDon
          WHERE MaHD IN (SELECT MaHD FROM inserted) GROUP BY MaHD) x ON x.MaHD = hd.MaHD;
END;
GO

-- 3b) DB-02: bao ve so sach. Quy uoc nhom la KHONG sua/xoa dong chi tiet (muon bo thi HUY ca don); app khong co luong
--     sua/xoa chi tiet hay xoa hoa don/phieu nhap, nen DB CHAN han (thay vi tinh chenh lech) de ton kho va TongTien
--     khong the lech khi ai do sua tay trong SSMS. Cac trigger AFTER nay THROW tieng Viet va huy ca giao dich.
--     Xu ly nhieu dong: kiem theo ca tap inserted / deleted, khong gia dinh 1 dong.
CREATE OR ALTER TRIGGER trg_CTHD_ChanSuaXoa ON ChiTietHoaDon
AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;      -- khong dong nao bi tac dong

    IF NOT EXISTS (SELECT 1 FROM inserted)             -- DELETE (ke ca xoa day chuyen tu HoaDon qua ON DELETE CASCADE)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 51021, N'Không được xóa chi tiết hóa đơn. Muốn bỏ đơn hãy chuyển trạng thái sang "Đã hủy".', 1;
    END

    IF UPDATE(MaHD) OR UPDATE(MaSP) OR UPDATE(SoLuong) OR UPDATE(DonGia) OR UPDATE(GiamGia)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 51022, N'Không được sửa sản phẩm, số lượng, đơn giá hoặc giảm giá của chi tiết hóa đơn. Muốn đổi hãy hủy đơn và lập đơn mới.', 1;
    END
END;
GO

CREATE OR ALTER TRIGGER trg_CTPN_ChanSuaXoa ON ChiTietPhieuNhap
AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;

    IF NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 51023, N'Không được xóa chi tiết phiếu nhập vì tồn kho đã được cộng theo phiếu.', 1;
    END

    IF UPDATE(MaPN) OR UPDATE(MaSP) OR UPDATE(SoLuong) OR UPDATE(DonGia)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 51024, N'Không được sửa sản phẩm, số lượng hoặc đơn giá của chi tiết phiếu nhập vì tồn kho đã được cộng theo phiếu.', 1;
    END
END;
GO

CREATE OR ALTER TRIGGER trg_HoaDon_ChanXoa ON HoaDon
AFTER DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 51025, N'Không được xóa hóa đơn. Muốn bỏ đơn hãy chuyển trạng thái sang "Đã hủy" để hoàn kho.', 1;
END;
GO

CREATE OR ALTER TRIGGER trg_PhieuNhap_ChanXoa ON PhieuNhap
AFTER DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 51026, N'Không được xóa phiếu nhập vì tồn kho đã được cộng theo phiếu.', 1;
END;
GO


-- ===== DB-05: CHECK =====
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_SanPham_TrangThai' AND parent_object_id = OBJECT_ID(N'dbo.SanPham'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SanPham WHERE TrangThai NOT IN (N'Đang bán', N'Ngừng bán'))
    BEGIN
        SELECT MaSP, TenSP, TrangThai FROM dbo.SanPham WHERE TrangThai NOT IN (N'Đang bán', N'Ngừng bán');
        THROW 51051, N'DB-05: SanPham.TrangThai có giá trị ngoài (Đang bán, Ngừng bán); sửa dữ liệu rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.SanPham WITH CHECK ADD CONSTRAINT CK_SanPham_TrangThai CHECK (TrangThai IN (N'Đang bán', N'Ngừng bán'));
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_HoaDon_LoaiBan' AND parent_object_id = OBJECT_ID(N'dbo.HoaDon'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.HoaDon WHERE LoaiBan NOT IN (N'Online', N'Tại quầy'))
    BEGIN
        SELECT MaHD, LoaiBan FROM dbo.HoaDon WHERE LoaiBan NOT IN (N'Online', N'Tại quầy');
        THROW 51052, N'DB-05: HoaDon.LoaiBan có giá trị ngoài (Online, Tại quầy); sửa dữ liệu rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.HoaDon WITH CHECK ADD CONSTRAINT CK_HoaDon_LoaiBan CHECK (LoaiBan IN (N'Online', N'Tại quầy'));
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_HoaDon_HinhThucTT' AND parent_object_id = OBJECT_ID(N'dbo.HoaDon'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.HoaDon WHERE HinhThucTT NOT IN (N'COD', N'Online', N'Tiền mặt'))
    BEGIN
        SELECT MaHD, HinhThucTT FROM dbo.HoaDon WHERE HinhThucTT NOT IN (N'COD', N'Online', N'Tiền mặt');
        THROW 51053, N'DB-05: HoaDon.HinhThucTT có giá trị ngoài (COD, Online, Tiền mặt); sửa dữ liệu rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.HoaDon WITH CHECK ADD CONSTRAINT CK_HoaDon_HinhThucTT CHECK (HinhThucTT IN (N'COD', N'Online', N'Tiền mặt'));
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_HoaDon_TongTien' AND parent_object_id = OBJECT_ID(N'dbo.HoaDon'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.HoaDon WHERE TongTien < 0)
    BEGIN
        SELECT MaHD, TongTien FROM dbo.HoaDon WHERE TongTien < 0;
        THROW 51054, N'DB-05: HoaDon.TongTien có giá trị âm; sửa dữ liệu rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.HoaDon WITH CHECK ADD CONSTRAINT CK_HoaDon_TongTien CHECK (TongTien >= 0);
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PhieuNhap_TongTien' AND parent_object_id = OBJECT_ID(N'dbo.PhieuNhap'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.PhieuNhap WHERE TongTien < 0)
    BEGIN
        SELECT MaPN, TongTien FROM dbo.PhieuNhap WHERE TongTien < 0;
        THROW 51055, N'DB-05: PhieuNhap.TongTien có giá trị âm; sửa dữ liệu rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.PhieuNhap WITH CHECK ADD CONSTRAINT CK_PhieuNhap_TongTien CHECK (TongTien >= 0);
END
GO
IF COL_LENGTH('dbo.HoaDon', 'TienKhachDua') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_HoaDon_TienKhachDua' AND parent_object_id = OBJECT_ID(N'dbo.HoaDon'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.HoaDon WHERE TienKhachDua < 0)
    BEGIN
        SELECT MaHD, TienKhachDua FROM dbo.HoaDon WHERE TienKhachDua < 0;
        THROW 51056, N'DB-05: HoaDon.TienKhachDua có giá trị âm; sửa dữ liệu rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.HoaDon WITH CHECK ADD CONSTRAINT CK_HoaDon_TienKhachDua CHECK (TienKhachDua IS NULL OR TienKhachDua >= 0);
END
GO

-- ===== DB-07: UNIQUE / CHECK dinh dang =====
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_NhanVien_Email' AND object_id = OBJECT_ID(N'dbo.NhanVien'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.NhanVien WHERE Email IS NOT NULL GROUP BY Email HAVING COUNT(*) > 1)
    BEGIN
        SELECT Email, COUNT(*) AS SoNhanVien FROM dbo.NhanVien WHERE Email IS NOT NULL GROUP BY Email HAVING COUNT(*) > 1;
        THROW 51071, N'DB-07: Email nhân viên bị trùng (xem danh sách trên); sửa dữ liệu rồi chạy lại.', 1;
    END
    CREATE UNIQUE INDEX UX_NhanVien_Email ON dbo.NhanVien(Email) WHERE Email IS NOT NULL;
END
GO
-- So sanh bieu thuc CHECK sau khi bo ky tu dinh dang do SQL Server them.
DECLARE @emailCheck NVARCHAR(MAX) = (
    SELECT definition FROM sys.check_constraints
    WHERE name = N'CK_KhachHang_Email' AND parent_object_id = OBJECT_ID(N'dbo.KhachHang')
);
DECLARE @emailCheckChuan NVARCHAR(MAX) =
    N'DATALENGTH(Email) = DATALENGTH(LTRIM(RTRIM(Email))) AND Email LIKE ''%_@_%'' AND CHARINDEX(''@'', Email, CHARINDEX(''@'', Email) + 1) = 0';
DECLARE @kyTuDinhDang NVARCHAR(8) = N'[]() ' + NCHAR(9) + NCHAR(13) + NCHAR(10);
SET @emailCheck = REPLACE(TRANSLATE(@emailCheck, @kyTuDinhDang, REPLICATE(N' ', 8)), N' ', N'');
SET @emailCheckChuan = REPLACE(TRANSLATE(@emailCheckChuan, @kyTuDinhDang, REPLICATE(N' ', 8)), N' ', N'');
IF @emailCheck IS NULL OR UPPER(@emailCheck) <> UPPER(@emailCheckChuan)
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.KhachHang
               WHERE NOT (DATALENGTH(Email) = DATALENGTH(LTRIM(RTRIM(Email))) AND Email LIKE '%_@_%' AND CHARINDEX('@', Email, CHARINDEX('@', Email) + 1) = 0))
    BEGIN
        SELECT MaKH, '[' + Email + ']' AS Email FROM dbo.KhachHang
        WHERE NOT (DATALENGTH(Email) = DATALENGTH(LTRIM(RTRIM(Email))) AND Email LIKE '%_@_%' AND CHARINDEX('@', Email, CHARINDEX('@', Email) + 1) = 0);
        THROW 51072, N'DB-07: Email khách hàng có khoảng trắng đầu/cuối hoặc sai dạng (xem danh sách trên); sửa dữ liệu rồi chạy lại.', 1;
    END
    -- DATALENGTH vi so sanh '=' trong SQL Server bo qua khoang trang cuoi
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    IF @emailCheck IS NOT NULL
        ALTER TABLE dbo.KhachHang DROP CONSTRAINT CK_KhachHang_Email;
    ALTER TABLE dbo.KhachHang WITH CHECK ADD CONSTRAINT CK_KhachHang_Email
        CHECK (DATALENGTH(Email) = DATALENGTH(LTRIM(RTRIM(Email))) AND Email LIKE '%_@_%' AND CHARINDEX('@', Email, CHARINDEX('@', Email) + 1) = 0);
    COMMIT TRANSACTION;
END
GO
IF OBJECT_ID(N'dbo.DanhGiaSanPham', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'UQ_DanhGia_KH_SP' AND parent_object_id = OBJECT_ID(N'dbo.DanhGiaSanPham'))
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.DanhGiaSanPham GROUP BY MaKH, MaSP HAVING COUNT(*) > 1)
    BEGIN
        SELECT MaKH, MaSP, COUNT(*) AS SoDanhGia, MIN(MaDG) AS MaDG_Dau, MAX(MaDG) AS MaDG_Cuoi
        FROM dbo.DanhGiaSanPham GROUP BY MaKH, MaSP HAVING COUNT(*) > 1;
        THROW 51073, N'DB-07: Có khách đánh giá một sản phẩm nhiều lần (xem danh sách trên); xử lý tay rồi chạy lại.', 1;
    END
    ALTER TABLE dbo.DanhGiaSanPham ADD CONSTRAINT UQ_DanhGia_KH_SP UNIQUE (MaKH, MaSP);
END
GO

-- ===== DB-06: chi muc cho cot khoa ngoai =====
IF OBJECT_ID(N'dbo.ChiTietHoaDon', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CTHD_SP' AND object_id = OBJECT_ID(N'dbo.ChiTietHoaDon'))
    CREATE INDEX IX_CTHD_SP ON dbo.ChiTietHoaDon(MaSP);
IF OBJECT_ID(N'dbo.ChiTietPhieuNhap', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CTPN_SP' AND object_id = OBJECT_ID(N'dbo.ChiTietPhieuNhap'))
    CREATE INDEX IX_CTPN_SP ON dbo.ChiTietPhieuNhap(MaSP);
IF OBJECT_ID(N'dbo.HoaDon', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_NV' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE INDEX IX_HoaDon_NV ON dbo.HoaDon(MaNV);
IF OBJECT_ID(N'dbo.HoaDon', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_CTKM' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE INDEX IX_HoaDon_CTKM ON dbo.HoaDon(MaCTKM);
IF OBJECT_ID(N'dbo.HoaDon', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_TrangThai' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE INDEX IX_HoaDon_TrangThai ON dbo.HoaDon(TrangThai);
IF OBJECT_ID(N'dbo.PhieuNhap', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuNhap_NCC' AND object_id = OBJECT_ID(N'dbo.PhieuNhap'))
    CREATE INDEX IX_PhieuNhap_NCC ON dbo.PhieuNhap(MaNCC);
IF OBJECT_ID(N'dbo.PhieuNhap', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuNhap_NV' AND object_id = OBJECT_ID(N'dbo.PhieuNhap'))
    CREATE INDEX IX_PhieuNhap_NV ON dbo.PhieuNhap(MaNV);
IF OBJECT_ID(N'dbo.KM_TheoSP', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KMSP_SP' AND object_id = OBJECT_ID(N'dbo.KM_TheoSP'))
    CREATE INDEX IX_KMSP_SP ON dbo.KM_TheoSP(MaSP);
IF OBJECT_ID(N'dbo.KM_TheoVoucher', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KMVC_CTKM' AND object_id = OBJECT_ID(N'dbo.KM_TheoVoucher'))
    CREATE INDEX IX_KMVC_CTKM ON dbo.KM_TheoVoucher(MaCTKM);
IF OBJECT_ID(N'dbo.PhanHoi', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhanHoi_KH' AND object_id = OBJECT_ID(N'dbo.PhanHoi'))
    CREATE INDEX IX_PhanHoi_KH ON dbo.PhanHoi(MaKH);
IF OBJECT_ID(N'dbo.HoaDon_Voucher', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HDVC_Voucher' AND object_id = OBJECT_ID(N'dbo.HoaDon_Voucher'))
    CREATE INDEX IX_HDVC_Voucher ON dbo.HoaDon_Voucher(MaVoucher);
GO
-- DanhGiaSanPham(MaKH): da co qua UNIQUE (MaKH, MaSP) o tren (cot dau la MaKH), khong can them chi muc rieng.
