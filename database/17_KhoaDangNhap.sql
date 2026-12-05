/* P5 / SEC-01 + SEC-06: khoa dang nhap tam thoi sau nhieu lan sai + "dau bao mat" de thu hoi cookie cu khi doi mat khau.
   Chay sau 01..16 tren CSDL hien co; chay lai nhieu lan van an toan (IF COL_LENGTH ... IS NULL), khong xoa / khong sua du lieu cu.
   - KhachHang.SoLanSaiLienTiep, KhoaDen (UTC): dem so lan sai mat khau lien tiep; du 5 lan thi KhoaDen = bay gio + 15 phut va dem ve 0.
     Dang nhap dung thi ung dung dat lai dem + KhoaDen. Gio trong KhoaDen la GIO UTC do ung dung ghi (khong dung GETDATE).
   - KhachHang.DauBaoMat: doi moi khi doi / dat lai mat khau; Web nhung gia tri nay vao cookie, cookie cu (dau khac) bi tu choi.
   - TaiKhoan.SoLanSaiLienTiep, KhoaDen: nhu tren cho dang nhap Desktop (nhan vien). */
USE BadmintonShop;
GO

IF COL_LENGTH('dbo.KhachHang', 'SoLanSaiLienTiep') IS NULL
    ALTER TABLE dbo.KhachHang ADD SoLanSaiLienTiep INT NOT NULL CONSTRAINT DF_KhachHang_SoLanSai DEFAULT 0;
GO
IF COL_LENGTH('dbo.KhachHang', 'KhoaDen') IS NULL
    ALTER TABLE dbo.KhachHang ADD KhoaDen DATETIME2(0) NULL;
GO
IF COL_LENGTH('dbo.KhachHang', 'DauBaoMat') IS NULL
    ALTER TABLE dbo.KhachHang ADD DauBaoMat UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_KhachHang_DauBaoMat DEFAULT NEWID();
GO
IF COL_LENGTH('dbo.TaiKhoan', 'SoLanSaiLienTiep') IS NULL
    ALTER TABLE dbo.TaiKhoan ADD SoLanSaiLienTiep INT NOT NULL CONSTRAINT DF_TaiKhoan_SoLanSai DEFAULT 0;
GO
IF COL_LENGTH('dbo.TaiKhoan', 'KhoaDen') IS NULL
    ALTER TABLE dbo.TaiKhoan ADD KhoaDen DATETIME2(0) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_KhachHang_SoLanSai')
    ALTER TABLE dbo.KhachHang ADD CONSTRAINT CK_KhachHang_SoLanSai CHECK (SoLanSaiLienTiep >= 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_TaiKhoan_SoLanSai')
    ALTER TABLE dbo.TaiKhoan ADD CONSTRAINT CK_TaiKhoan_SoLanSai CHECK (SoLanSaiLienTiep >= 0);
GO
