/* P2 / DB-04 + DB-09: du lieu mau nhat quan cho CSDL hien co. Chay sau 01..15 (can 11 cho cot GhiChu). Chay lai an toan:
   moi phan co dau hieu / dieu kien khop chinh xac dong mau, khong dong vao du lieu nguoi dung nhap.
   A. DB-09  3 khach Ha Noi (kh.hn01..03) co MatKhau = 'KHONG_DANG_NHAP' (khong phai hash) -> hash BCrypt cua chuoi ngau nhien da bo
             (van khong dang nhap duoc). Chi doi dong con dung chuoi danh dau.
   B. DB-09  lui ngay 2 phieu nhap mau ve truoc ngay ban dau tien (phieu 01/08 NCC 6 NV 2 -> 25/06; phieu 22/09 NCC 1 NV 4 -> 05/07).
             Khop dung MaPN + ngay + NCC + NV + TongTien cua phieu mau; phieu da doi hoac khong khop thi bo qua.
   C. DB-09  don mau so 22 da dung WELCOME10 (DaDung = 1) nhung chua co dong HoaDon_Voucher -> them dong lien ket
             (chi khi don 22 ton tai, chua huy, MaCTKM dung CTKM cua WELCOME10, chua co lien ket, va DaDung du so luot).
             KHONG tu tao lien ket cho HETLUOT (DaDung = 3 nhung khong biet 3 don nao): chi ap dung cho CAI MOI (03_SampleData).
   D. DB-04  30 hoa don "Tại quầy" co MaNV, trai thang 01-11/2026 (du 4 quy), di qua trigger; dau hieu GhiChu = N'[MAU_SV4]'. */
USE BadmintonShop;
GO

-- ===== A. DB-09: mat khau 3 khach Ha Noi =====
UPDATE dbo.KhachHang SET MatKhau = '$2a$11$a9UK5gOPGiRy1WQG5wvp4uk4x4NxezBcBtwod/xzuszkCfkbO6AyW' WHERE Email = 'kh.hn01@example.com' AND MatKhau = 'KHONG_DANG_NHAP';
UPDATE dbo.KhachHang SET MatKhau = '$2a$11$YDek99EeyW72cDipIzDdv.nyoky7dU5Wb8hMjOvEO6Y3BvnY72Vhq' WHERE Email = 'kh.hn02@example.com' AND MatKhau = 'KHONG_DANG_NHAP';
UPDATE dbo.KhachHang SET MatKhau = '$2a$11$xG01Zhh7IuNU/t1fOCOycuYE8WYCQ97vPCFx8O0YVQFORGAh6qdWe' WHERE Email = 'kh.hn03@example.com' AND MatKhau = 'KHONG_DANG_NHAP';
-- khach thu cua SV3 (sv3.test*@example.com, chi tao khi it hon 5 khach hoat dong) neu con chuoi danh dau
UPDATE dbo.KhachHang SET MatKhau = '$2a$11$a9UK5gOPGiRy1WQG5wvp4uk4x4NxezBcBtwod/xzuszkCfkbO6AyW' WHERE Email LIKE 'sv3.test_@example.com' AND MatKhau = 'KHONG_DANG_NHAP';
GO

-- ===== B. DB-09: phieu nhap mau phai truoc ngay ban dau tien =====
UPDATE dbo.PhieuNhap SET NgayNhap = '2026-06-25'
WHERE MaPN = 5 AND NgayNhap = '2026-08-01' AND MaNCC = 6 AND MaNV = 2 AND TongTien = 15000000;
UPDATE dbo.PhieuNhap SET NgayNhap = '2026-07-05'
WHERE MaPN = 6 AND NgayNhap = '2026-09-22' AND MaNCC = 1 AND MaNV = 4 AND TongTien = 63800000;
GO

-- ===== C. DB-09: don 22 dung WELCOME10 =====
INSERT INTO dbo.HoaDon_Voucher (MaHD, MaVoucher)
SELECT h.MaHD, v.MaVoucher
FROM dbo.HoaDon h
JOIN dbo.KM_TheoVoucher v ON v.MaVoucher = 'WELCOME10' AND v.MaCTKM = h.MaCTKM
WHERE h.MaHD = 22 AND h.LoaiBan = N'Online' AND h.TrangThai <> N'Đã hủy' AND h.TienGiamGia > 0
  AND NOT EXISTS (SELECT 1 FROM dbo.HoaDon_Voucher x WHERE x.MaHD = h.MaHD)
  AND v.DaDung > (SELECT COUNT(*) FROM dbo.HoaDon_Voucher y JOIN dbo.HoaDon hy ON hy.MaHD = y.MaHD
                  WHERE y.MaVoucher = v.MaVoucher AND hy.TrangThai <> N'Đã hủy');
GO

-- ===== D. DB-04: hoa don tai quay mau =====
IF COL_LENGTH('dbo.HoaDon', 'GhiChu') IS NULL
    THROW 51040, N'Thiếu cột HoaDon.GhiChu: chạy 11_SV3_GhiChuDon.sql trước.', 1;
GO
-- DB-04: 30 hoa don "Tại quầy" (POS) co MaNV, trai 11 thang cua nam 2026 (du 4 quy). Lan luot: nhan vien ban hang (2 nguoi),
-- thinh thoang quan ly. Di qua trigger: tru ton, tinh TongTien; nhap bo sung TRUOC ngay ban dau tien neu can.
-- Da co HoaDon.GhiChu = N'[MAU_SV4]' thi chi cap nhat KM hoa don neu ket qua thay doi.
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM HoaDon WITH (UPDLOCK, HOLDLOCK) WHERE GhiChu = N'[MAU_SV4]' AND LoaiBan = N'Tại quầy')
BEGIN

    DECLARE @nvBan1 INT = (SELECT MIN(MaNV) FROM NhanVien WHERE Email = 'nhanvien@shopcaulong.vn');
    DECLARE @nvBan2 INT = (SELECT MIN(MaNV) FROM NhanVien WHERE Email = 'nghi@shopcaulong.vn');
    DECLARE @nvQL   INT = (SELECT MIN(MaNV) FROM NhanVien WHERE Email = 'quanly@shopcaulong.vn');
    DECLARE @nvKho  INT = (SELECT MIN(MaNV) FROM NhanVien WHERE Email = 'kho@shopcaulong.vn');
    IF @nvBan1 IS NULL OR @nvBan2 IS NULL OR @nvQL IS NULL OR @nvKho IS NULL
        THROW 51030, N'Thiếu nhân viên mẫu (nhanvien/nghi/quanly/kho @shopcaulong.vn) để tạo hóa đơn tại quầy mẫu.', 1;

    -- stt, ngay lap, nhan vien (1 = ban hang 1, 2 = ban hang 2, 3 = quan ly)
    DECLARE @pos TABLE (stt INT PRIMARY KEY, NgayLap DATETIME NOT NULL, Loai INT NOT NULL);
    INSERT INTO @pos (stt, NgayLap, Loai) VALUES
     ( 1,'20260112 10:30',1),( 2,'20260124 15:10',2),
     ( 3,'20260205 09:40',1),( 4,'20260214 16:20',2),( 5,'20260227 11:00',1),
     ( 6,'20260308 14:00',2),( 7,'20260321 10:15',1),
     ( 8,'20260406 09:30',1),( 9,'20260418 17:00',2),(10,'20260429 13:20',1),
     (11,'20260510 10:00',2),(12,'20260523 15:45',1),
     (13,'20260606 11:30',1),(14,'20260618 09:50',2),(15,'20260628 16:40',1),
     (16,'20260708 10:10',2),(17,'20260716 14:25',1),(18,'20260729 11:45',1),
     (19,'20260807 09:15',2),(20,'20260815 17:20',1),(21,'20260826 12:00',3),
     (22,'20260904 10:40',1),(23,'20260913 15:30',3),(24,'20260925 11:20',1),
     (25,'20261003 09:00',1),(26,'20261014 14:10',3),(27,'20261026 16:00',1),
     (28,'20261104 10:20',1),(29,'20261115 13:40',3),(30,'20261122 17:10',1);

    DECLARE @ctpos TABLE (stt INT NOT NULL, MaSP INT NOT NULL, SL INT NOT NULL, PRIMARY KEY (stt, MaSP));
    INSERT INTO @ctpos (stt, MaSP, SL) VALUES
     ( 1, 5,2),( 1, 2,1),
     ( 2, 1,1),( 2, 2,1),
     ( 3, 5,1),( 3, 7,1),
     ( 4, 5,1),( 4, 2,1),
     ( 5, 3,1),( 5, 8,1),
     ( 6, 5,2),( 6, 1,1),
     ( 7, 5,2),( 7, 7,1),
     ( 8, 4,1),( 8, 9,2),
     ( 9, 5,1),( 9, 9,1),
     (10, 5,1),(10, 9,2),
     (11, 2,1),(11, 9,2),
     (12, 5,2),(12, 9,2),
     (13, 3,1),(13, 9,1),
     (14, 6,3),(14, 5,1),
     (15,11,2),(15,12,3),
     (16,10,1),(16,11,3),
     (17, 6,2),(17, 8,1),
     (18, 4,1),(18,11,2),(18,12,2),
     (19, 5,1),(19,10,1),(19, 6,2),
     (20, 9,1),(20,12,3),
     (21, 1,1),(21,11,1),
     (22, 6,2),(22,10,1),
     (23, 2,1),(23,12,2),
     (24, 5,1),(24, 9,1),(24,11,2),
     (25, 5,1),(25, 6,2),(25,12,2),
     (26,13,1),
     (27,28,1),(27,36,2),(27,39,1),
     (28,19,1),(28,21,2),(28,12,2),
     (29, 2,1),(29,40,2),
     (30, 6,2),(30,36,1),(30, 5,1);

    IF EXISTS (SELECT 1 FROM @ctpos c WHERE NOT EXISTS (SELECT 1 FROM SanPham s WHERE s.MaSP = c.MaSP AND s.TrangThai = N'Đang bán'))
        THROW 51031, N'Thiếu sản phẩm mẫu (MaSP 1-13, 19, 21, 28, 36, 39, 40 đang bán) để tạo hóa đơn tại quầy mẫu.', 1;

    -- Nhap bo sung neu thieu ton hoac chua co phieu nhap vao ngay ban dau tien.
    DECLARE @thieu TABLE (MaSP INT PRIMARY KEY, Can INT NOT NULL, NgayDau DATETIME NOT NULL);
    ;WITH NhuCau AS (
        SELECT c.MaSP, SUM(c.SL) AS SL, MIN(p.NgayLap) AS NgayDau
        FROM @ctpos c JOIN @pos p ON p.stt = c.stt
        GROUP BY c.MaSP
    )
    INSERT INTO @thieu (MaSP, Can, NgayDau)
    SELECT c.MaSP, CASE WHEN n.NgayNhap IS NULL OR n.NgayNhap > d.NgayDau THEN c.SL + 3
                        ELSE c.SL - s.SoLuongTon + 3 END,
           d.NgayDau
    FROM NhuCau c
    JOIN SanPham s ON s.MaSP = c.MaSP
    OUTER APPLY (
        SELECT MIN(h.NgayLap) AS NgayLap
        FROM ChiTietHoaDon ct JOIN HoaDon h ON h.MaHD = ct.MaHD
        WHERE ct.MaSP = c.MaSP
    ) b
    CROSS APPLY (VALUES (CASE WHEN b.NgayLap < c.NgayDau THEN b.NgayLap ELSE c.NgayDau END)) d(NgayDau)
    OUTER APPLY (
        SELECT MIN(p.NgayNhap) AS NgayNhap
        FROM ChiTietPhieuNhap ct JOIN PhieuNhap p ON p.MaPN = ct.MaPN
        WHERE ct.MaSP = c.MaSP
    ) n
    WHERE c.SL > s.SoLuongTon - 3 OR n.NgayNhap IS NULL OR n.NgayNhap > d.NgayDau;
    IF EXISTS (SELECT 1 FROM @thieu)
    BEGIN
        DECLARE @ncc INT = (SELECT MIN(MaNCC) FROM NhaCungCap), @pnBS INT;
        IF @ncc IS NULL THROW 51032, N'Chưa có nhà cung cấp để nhập bổ sung hàng cho hóa đơn mẫu.', 1;
        INSERT INTO PhieuNhap (NgayNhap, MaNCC, MaNV)
        SELECT DATEADD(DAY, -1, CAST(MIN(NgayDau) AS DATE)), @ncc, @nvKho FROM @thieu;
        SET @pnBS = SCOPE_IDENTITY();
        INSERT INTO ChiTietPhieuNhap (MaPN, MaSP, SoLuong, DonGia)
        SELECT @pnBS, t.MaSP, t.Can, CAST(ROUND(s.DonGiaBan * 0.7, 0) AS DECIMAL(18,0))
        FROM @thieu t JOIN SanPham s ON s.MaSP = t.MaSP;
    END

    DECLARE @s INT = 1, @hd INT;
    WHILE @s <= (SELECT MAX(stt) FROM @pos)
    BEGIN
        INSERT INTO HoaDon (MaKH, MaNV, NgayLap, LoaiBan, HinhThucTT, TrangThai, GhiChu)
        SELECT NULL, CASE Loai WHEN 1 THEN @nvBan1 WHEN 2 THEN @nvBan2 ELSE @nvQL END, NgayLap,
               N'Tại quầy', N'Tiền mặt', N'Hoàn thành', N'[MAU_SV4]'
        FROM @pos WHERE stt = @s;
        SET @hd = SCOPE_IDENTITY();

        -- Ap % giam theo SP cao nhat con hieu luc vao ngay lap; trigger tru ton va tinh tien hang.
        INSERT INTO ChiTietHoaDon (MaHD, MaSP, SoLuong, DonGia, GiamGia)
        SELECT @hd, c.MaSP, c.SL, sp.DonGiaBan, ISNULL(km.PhanTramGG, 0)
        FROM @ctpos c
        JOIN SanPham sp ON sp.MaSP = c.MaSP
        JOIN @pos p ON p.stt = c.stt
        OUTER APPLY (
            SELECT MAX(t.PhanTramGG) AS PhanTramGG
            FROM KM_TheoSP t JOIN CTKM k ON k.MaCTKM = t.MaCTKM
            WHERE t.MaSP = c.MaSP AND k.TrangThai = 1
              AND CAST(p.NgayLap AS DATE) BETWEEN k.NgayBatDau AND k.NgayKetThuc
        ) km
        WHERE c.stt = @s;

        SET @s += 1;
    END
END

-- Lay tong ThanhTien da giam theo SP. ROUND cua SQL lam tron nua dong ra xa 0 nhu TienGiamTu;
-- PhanTramGG tu 0 den 100 nen tien giam khong vuot tong. Trigger tu tinh lai TongTien khi UPDATE.
UPDATE h
SET h.MaCTKM = b.MaCTKM, h.TienGiamGia = g.TienGiamGia
FROM HoaDon h
CROSS APPLY (
    SELECT CAST(ISNULL(SUM(c.ThanhTien), 0) AS DECIMAL(18,0)) AS TongTienHang
    FROM ChiTietHoaDon c WHERE c.MaHD = h.MaHD
) t
OUTER APPLY (
    SELECT TOP (1) b.MaCTKM, b.PhanTramGG
    FROM KM_TheoHD b JOIN CTKM k ON k.MaCTKM = b.MaCTKM
    WHERE k.TrangThai = 1 AND CAST(h.NgayLap AS DATE) BETWEEN k.NgayBatDau AND k.NgayKetThuc
      AND b.TongTienToiThieu <= t.TongTienHang
    ORDER BY b.PhanTramGG DESC, b.TongTienToiThieu DESC, b.MaCTKM
) b
CROSS APPLY (VALUES (CAST(ROUND(t.TongTienHang * ISNULL(b.PhanTramGG, 0) / 100.0, 0) AS DECIMAL(18,0)))) g(TienGiamGia)
WHERE h.GhiChu = N'[MAU_SV4]' AND h.LoaiBan = N'Tại quầy'
  AND (EXISTS (SELECT h.MaCTKM, h.TienGiamGia EXCEPT SELECT b.MaCTKM, g.TienGiamGia)
       OR h.TongTien <> t.TongTienHang - g.TienGiamGia);

COMMIT TRANSACTION;
GO
