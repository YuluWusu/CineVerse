using System;
using System.Collections.Generic;
using System.Linq;
using System.Data.Entity;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class TicketActionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }

        public static TicketActionResult Ok(string message)
        {
            return new TicketActionResult { Success = true, Message = message };
        }

        public static TicketActionResult Fail(string message)
        {
            return new TicketActionResult { Success = false, Message = message };
        }
    }

    public class TicketService
    {
        private QL_VEPHIMEntities db;

        public TicketService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public TicketService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        public List<VE> GetAllTickets(string searchSdt = null, string searchMaLich = null)
        {
            var ves = db.VEs
                .Include(v => v.DONHANG.KHACHHANG.TAIKHOAN)
                .Include(v => v.LICHCHIEU.PHIM)
                .Include(v => v.LICHCHIEU.KHUNGGIO)
                .Include(v => v.LICHCHIEU.PHONGCHIEU.RAPCHIEU)
                .Include(v => v.GHE.LOAIGHE)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchSdt))
            {
                string sdtTrim = searchSdt.Trim();
                ves = ves.Where(v => v.DONHANG != null &&
                                     v.DONHANG.KHACHHANG != null &&
                                     v.DONHANG.KHACHHANG.TAIKHOAN != null &&
                                     v.DONHANG.KHACHHANG.TAIKHOAN.SDT.Contains(sdtTrim));
            }
            if (!string.IsNullOrEmpty(searchMaLich))
            {
                string lichTrim = searchMaLich.Trim();
                ves = ves.Where(v => v.MA_LICHCHIEU.Contains(lichTrim));
            }

            return ves.OrderByDescending(v => v.DONHANG.NGAYDAT).ToList();
        }

        public TicketActionResult UpdateTicketStatus(string id, string status)
        {
            if (string.IsNullOrWhiteSpace(id)) return TicketActionResult.Fail("Mã vé không hợp lệ.");

            string trimmed = id.Trim();
            var ve = db.VEs.FirstOrDefault(v => v.MA_VE.Trim() == trimmed);
            if (ve == null) return TicketActionResult.Fail("Không tìm thấy vé cần cập nhật.");

            ve.TRANGTHAI = status;
            db.SaveChanges();
            return TicketActionResult.Ok("Cập nhật trạng thái vé thành công!");
        }

        public TicketActionResult DeleteTicket(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return TicketActionResult.Fail("Mã vé không hợp lệ.");

            string trimmed = id.Trim();
            var ve = db.VEs
                .Include(v => v.DONHANG.VEs)
                .Include(v => v.DONHANG.CHITIET_BAPNUOC)
                .FirstOrDefault(v => v.MA_VE.Trim() == trimmed);

            var validation = ValidateTicketDeletion(ve);
            if (!validation.Success) return validation;

            SyncOrderTotalsAfterTicketRemoval(ve);
            db.VEs.Remove(ve);
            db.SaveChanges();
            return TicketActionResult.Ok("Xóa vé thành công!");
        }

        private static void SyncOrderTotalsAfterTicketRemoval(VE ve)
        {
            var donHang = ve != null ? ve.DONHANG : null;
            if (donHang == null) return;

            string veStatus = (ve.TRANGTHAI ?? "").Trim();
            bool isOrderCancelled = string.Equals((donHang.TRANGTHAI ?? "").Trim(), "DaHuy", StringComparison.OrdinalIgnoreCase);
            if (isOrderCancelled || veStatus == "Đã hủy") return;

            donHang.TIENVE = Math.Max(0m, donHang.TIENVE - ve.DONGIA);
            donHang.TONGTIEN = Math.Max(0m, donHang.TIENVE + donHang.TIENMONAN - donHang.TIENGIAM);
        }

        private static TicketActionResult ValidateTicketDeletion(VE ve)
        {
            if (ve == null)
            {
                return TicketActionResult.Fail("Không tìm thấy vé cần xóa.");
            }

            string veStatus = (ve.TRANGTHAI ?? "").Trim();
            if (veStatus == "Đã thanh toán" || veStatus == "Đã check-in")
            {
                return TicketActionResult.Fail("Không thể xóa vé đã thanh toán hoặc đã check-in. Vui lòng xử lý tại Quản lý Đơn hàng.");
            }

            var donHang = ve.DONHANG;
            if (donHang == null) return TicketActionResult.Ok(null);

            bool isOrderPaid = string.Equals((donHang.TRANGTHAI ?? "").Trim(), "DaThanhToan", StringComparison.OrdinalIgnoreCase)
                            || string.Equals((donHang.TRANGTHAITHANHTOAN ?? "").Trim(), "DaThanhToan", StringComparison.OrdinalIgnoreCase);
            if (isOrderPaid)
            {
                return TicketActionResult.Fail("Không thể xóa vé thuộc đơn hàng đã thanh toán. Vui lòng xử lý tại Quản lý Đơn hàng.");
            }

            bool isOrderCancelled = string.Equals((donHang.TRANGTHAI ?? "").Trim(), "DaHuy", StringComparison.OrdinalIgnoreCase);
            if (!isOrderCancelled && donHang.VEs.Count <= 1 && !donHang.CHITIET_BAPNUOC.Any())
            {
                return TicketActionResult.Fail("Không thể xóa lẻ vé cuối cùng của đơn hàng chưa thanh toán. Vui lòng hủy đơn tại Quản lý Đơn hàng.");
            }

            return TicketActionResult.Ok(null);
        }
    }
}
