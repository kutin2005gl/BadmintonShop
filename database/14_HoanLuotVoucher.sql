/* DB-03 / LOG-03: huy don phai hoan lai luot voucher.
   Truoc day trigger trg_HoaDon_CapNhat chi hoan kho khi don chuyen sang 'Đã hủy', con KM_TheoVoucher.DaDung
   van giu nguyen nen ma bi "mat luot" vinh vien (ca khi khach huy tren Web lan nhan vien huy tren Desktop).
   Script nay thay trigger bang ban moi: cung transaction voi hoan kho, hoan dung 1 lan cho moi don vua chuyen sang huy
   (UPDATE nhieu don 1 lenh van dung, DaDung khong xuong am). KhachDaDungVoucher van dung vi don huy khong tinh la da dung.
   Chay sau 01/02 (va 12) tren CSDL hien co; CREATE OR ALTER nen chay lai nhieu lan van an toan, khong xoa du lieu.
   Luu y: don da huy TRUOC khi chay script nay khong duoc hoan tu dong (khong the biet luot da hoan hay chua);
   neu can, chinh KM_TheoVoucher.DaDung bang tay hoac qua man hinh Khuyen mai. */
USE BadmintonShop;
GO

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
