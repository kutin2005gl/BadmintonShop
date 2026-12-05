/* Thanh toan online gia lap: danh dau don da thanh toan de khong mo lai cong thanh toan va khong cho khach tu huy don da tra tien.
   Chay sau 01..17 tren CSDL hien co; chay lai nhieu lan van an toan (IF COL_LENGTH ... IS NULL), khong xoa / khong sua du lieu cu.
   - HoaDon.DaThanhToan: 0 = chua thanh toan (mac dinh, ke ca don cu), 1 = da thanh toan online (gia lap).
   - HoaDon.NgayThanhToan: thoi diem ghi nhan thanh toan (gio may chu), NULL neu chua thanh toan. */
USE BadmintonShop;
GO

IF COL_LENGTH('dbo.HoaDon', 'DaThanhToan') IS NULL
    ALTER TABLE dbo.HoaDon ADD DaThanhToan BIT NOT NULL CONSTRAINT DF_HoaDon_DaThanhToan DEFAULT 0;
GO
IF COL_LENGTH('dbo.HoaDon', 'NgayThanhToan') IS NULL
    ALTER TABLE dbo.HoaDon ADD NgayThanhToan DATETIME NULL;
GO
