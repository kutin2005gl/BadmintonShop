/* =====================================================================
   BadmintonShop - 02_Triggers.sql
   Trigger cap nhat ton kho + tong tien.  Nguoi phu trach: SV1
   Quy uoc cua nhom: KHONG sua/xoa dong chi tiet; muon bo thi HUY ca don.
   ===================================================================== */
USE BadmintonShop;
GO

-- 1) Nhap hang: tang ton kho + tinh lai tong tien phieu nhap
CREATE OR ALTER TRIGGER trg_CTPN_TangTon ON ChiTietPhieuNhap
AFTER INSERT AS
BEGIN
    SET NOCOUNT ON;

    -- Gop theo MaSP: 1 lenh INSERT nhieu dong cung MaSP (nhieu phieu) phai cong du tat ca
    UPDATE sp SET sp.SoLuongTon = sp.SoLuongTon + x.SL
    FROM SanPham sp
    JOIN (SELECT MaSP, SUM(SoLuong) AS SL FROM inserted GROUP BY MaSP) x ON x.MaSP = sp.MaSP;

    UPDATE pn SET pn.TongTien = (SELECT ISNULL(SUM(ThanhTien), 0)
                                 FROM ChiTietPhieuNhap WHERE MaPN = pn.MaPN)
    FROM PhieuNhap pn WHERE pn.MaPN IN (SELECT MaPN FROM inserted);
END;
GO

-- 2) Ban hang (web + POS): chan ban qua ton, giam ton kho, tinh lai tong tien hoa don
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

-- 3) Hoa don: huy don thi tra hang ve kho va hoan luot voucher (HoaDon_Voucher -> KM_TheoVoucher.DaDung);
--    khong cho "mo lai" don da huy; doi TienGiamGia thi tinh lai TongTien.
CREATE OR ALTER TRIGGER trg_HoaDon_CapNhat ON HoaDon
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;

    IF UPDATE(TrangThai)
    BEGIN
        IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.MaHD = i.MaHD
                   WHERE d.TrangThai = N'Đã hủy' AND i.TrangThai <> N'Đã hủy')
        BEGIN
            RAISERROR (N'Khong the mo lai don hang da huy.', 16, 1);
            ROLLBACK TRANSACTION;
            RETURN;
        END

        -- Don vua chuyen sang "Đã hủy": cong lai ton kho
        UPDATE sp SET sp.SoLuongTon = sp.SoLuongTon + x.SL
        FROM SanPham sp
        JOIN (SELECT ct.MaSP, SUM(ct.SoLuong) AS SL
              FROM ChiTietHoaDon ct
              JOIN inserted i ON i.MaHD = ct.MaHD
              JOIN deleted  d ON d.MaHD = i.MaHD
              WHERE i.TrangThai = N'Đã hủy' AND d.TrangThai <> N'Đã hủy'
              GROUP BY ct.MaSP) x ON x.MaSP = sp.MaSP;

        -- Don vua chuyen sang "Đã hủy": hoan lai luot voucher da tru luc dat (cung giao dich voi hoan kho).
        -- Chi tinh don CHUYEN trang thai (d <> 'Đã hủy' -> i = 'Đã hủy') nen cap nhat lai don da huy khong hoan lan 2;
        -- GROUP BY de UPDATE nhieu don cung ma voucher chi tac dong 1 dong; khong de DaDung < 0.
        UPDATE v SET v.DaDung = CASE WHEN v.DaDung - x.SL < 0 THEN 0 ELSE v.DaDung - x.SL END
        FROM KM_TheoVoucher v
        JOIN (SELECT hv.MaVoucher, COUNT(*) AS SL
              FROM HoaDon_Voucher hv
              JOIN inserted i ON i.MaHD = hv.MaHD
              JOIN deleted  d ON d.MaHD = i.MaHD
              WHERE i.TrangThai = N'Đã hủy' AND d.TrangThai <> N'Đã hủy'
              GROUP BY hv.MaVoucher) x ON x.MaVoucher = v.MaVoucher;
    END

    IF UPDATE(TienGiamGia)
    BEGIN
        UPDATE hd SET hd.TongTien =
            CASE WHEN ISNULL(x.Tong, 0) - hd.TienGiamGia < 0 THEN 0
                 ELSE ISNULL(x.Tong, 0) - hd.TienGiamGia END
        FROM HoaDon hd
        LEFT JOIN (SELECT MaHD, SUM(ThanhTien) AS Tong FROM ChiTietHoaDon GROUP BY MaHD) x
               ON x.MaHD = hd.MaHD
        WHERE hd.MaHD IN (SELECT MaHD FROM inserted);
    END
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

-- 4) Thu tuc kiem tra ton kho (SV3 / SV4 goi truoc khi dat hang / tinh tien POS)
CREATE OR ALTER PROCEDURE sp_KiemTraTonKho
    @MaSP INT, @SoLuong INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CASE WHEN SoLuongTon >= @SoLuong THEN 1 ELSE 0 END AS DuHang, SoLuongTon
    FROM SanPham WHERE MaSP = @MaSP;
END;
GO
