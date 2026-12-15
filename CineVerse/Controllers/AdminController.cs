using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;
using DoAn_QuanLyVeXemPhimTrucTiep.Services;
using System.IO;
using System.Data.Entity;
using DoAn_QuanLyVeXemPhimTrucTiep.Filters;
using DoAn_QuanLyVeXemPhimTrucTiep.Helpers;
using DoAn_QuanLyVeXemPhimTrucTiep.Controllers.Api;
namespace DoAn_QuanLyVeXemPhimTrucTiep.Controllers
{
    [PhanQuyen("ADMIN")]
    public class AdminController : Controller
    {
        private readonly MovieService movieService = new MovieService();
        private readonly CinemaService cinemaService = new CinemaService();
        private readonly ScheduleService scheduleService = new ScheduleService();
        private readonly ReportService reportService = new ReportService();
        private readonly TicketService ticketService = new TicketService();
        private readonly CustomerService customerService = new CustomerService();
        private readonly PromotionService promotionService = new PromotionService();
        private readonly FnBService _fnBService = new FnBService();
        private readonly PhimAPIController api = new PhimAPIController();

        // GET: Admin/Index (Dashboard)
        public ActionResult Index()
        {
            ViewBag.TotalRevenue = reportService.GetTotalRevenue();
            ViewBag.TotalTickets = reportService.GetTotalTickets();
            ViewBag.TotalMovies = reportService.GetTotalMovies();
            ViewBag.TotalCustomers = reportService.GetTotalCustomers();
            ViewBag.RecentTickets = reportService.GetRecentTickets(6);

            using (var db = new QL_VEPHIMEntities())
            {
                ViewBag.RapList = db.RAPCHIEUx.OrderBy(r => r.TEN_RAP).ToList();
            }

            ViewBag.InitialAnalytics = reportService.GetAnalytics("7days", null);

            return View();
        }

        [HttpGet]
        public JsonResult GetAnalyticsData(string timeRange, string maRap, string tuNgay, string denNgay)
        {
            try
            {
                DateTime? tNgay = null;
                DateTime? dNgay = null;
                if (!string.IsNullOrEmpty(tuNgay) && DateTime.TryParse(tuNgay, out DateTime parsedTu))
                {
                    tNgay = parsedTu;
                }
                if (!string.IsNullOrEmpty(denNgay) && DateTime.TryParse(denNgay, out DateTime parsedDen))
                {
                    dNgay = parsedDen;
                }

                var data = reportService.GetAnalytics(timeRange, maRap, tNgay, dNgay);
                return Json(new { success = true, data = data }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message }, JsonRequestBehavior.AllowGet);
            }
        }

        [HttpGet]
        public ActionResult XuatBaoCaoDoanhThu(string timeRange, string maRap, string tuNgay, string denNgay)
        {
            DateTime? tNgay = null;
            DateTime? dNgay = null;
            if (!string.IsNullOrEmpty(tuNgay) && DateTime.TryParse(tuNgay, out DateTime parsedTu))
            {
                tNgay = parsedTu;
            }
            if (!string.IsNullOrEmpty(denNgay) && DateTime.TryParse(denNgay, out DateTime parsedDen))
            {
                dNgay = parsedDen;
            }

            var exportList = reportService.GetExportData(timeRange, maRap, tNgay, dNgay);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Mã đơn hàng,Ngày đặt,Khách hàng,Số điện thoại,Phim,Cụm rạp,Phòng chiếu,Giờ chiếu,Số vé,Ghế,Tiền vé (VNĐ),Tiền bắp nước (VNĐ),Tiền giảm (VNĐ),Tổng thanh toán (VNĐ),Phương thức thanh toán,Trạng thái,Mã Check-in");

            foreach (var item in exportList)
            {
                string khach = "\"" + (item.TenKhachHang ?? "").Replace("\"", "\"\"") + "\"";
                string phim = "\"" + (item.TenPhim ?? "").Replace("\"", "\"\"") + "\"";
                string rap = "\"" + (item.TenRap ?? "").Replace("\"", "\"\"") + "\"";
                string phong = "\"" + (item.TenPhong ?? "").Replace("\"", "\"\"") + "\"";
                string ghe = "\"" + (item.DanhSachGhe ?? "").Replace("\"", "\"\"") + "\"";
                string pt = "\"" + (item.PhuongThucThanhToan ?? "").Replace("\"", "\"\"") + "\"";

                sb.AppendLine($"{item.MaDonHang},{item.NgayDat:yyyy-MM-dd HH:mm},{khach},'{item.SoDienThoai},{phim},{rap},{phong},{item.GioChieu},{item.SoVe},{ghe},{item.TienVe:0},{item.TienBapNuoc:0},{item.TienGiam:0},{item.TongTien:0},{pt},{item.TrangThaiThanhToan},{item.MaCheckIn}");
            }

            byte[] bom = new byte[] { 0xEF, 0xBB, 0xBF };
            byte[] textBytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
            byte[] fileBytes = new byte[bom.Length + textBytes.Length];
            Buffer.BlockCopy(bom, 0, fileBytes, 0, bom.Length);
            Buffer.BlockCopy(textBytes, 0, fileBytes, bom.Length, textBytes.Length);

            string fileName = $"BaoCao_DoanhThu_CineVerse_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            return File(fileBytes, "text/csv; charset=utf-8", fileName);
        }

        // ========================= QUẢN LÝ PHIM =========================
        public ActionResult QuanLyPhim()
        {
            return View(movieService.GetAllMovies());
        }

        public ActionResult ThemPhim()
        {
            ViewBag.Title = "Thêm Phim Mới";
            ViewBag.TheLoais = movieService.GetAllGenres();
            return View();
        }

        [HttpPost]
        [ValidateInput(false)]
        [ValidateAntiForgeryToken]
        public ActionResult ThemPhim(PHIM phim, HttpPostedFileBase fileUpload, string[] selectedTheLoais)
        {
            if (string.IsNullOrWhiteSpace(phim.TEN_PHIM))
                ModelState.AddModelError("TEN_PHIM",
                    "Tên phim không được để trống.");

            if (!phim.THOILUONG.HasValue || phim.THOILUONG.Value <= 0)
                ModelState.AddModelError("THOILUONG",
                    "Thời lượng phim phải lớn hơn 0 phút.");

            if (!phim.NGAYKHOICHIEU.HasValue) ModelState.AddModelError("NGAYKHOICHIEU", "Vui lòng chọn ngày khởi chiếu.");
            if (string.IsNullOrWhiteSpace(phim.DAO_DIEN)) ModelState.AddModelError("DAO_DIEN", "Vui lòng nhập đạo diễn.");
            if (string.IsNullOrWhiteSpace(phim.DIEN_VIEN)) ModelState.AddModelError("DIEN_VIEN", "Vui lòng nhập diễn viên.");
            if (string.IsNullOrWhiteSpace(phim.MOTA)) ModelState.AddModelError("MOTA", "Vui lòng nhập mô tả phim.");
            if (fileUpload == null || fileUpload.ContentLength == 0) ModelState.AddModelError("fileUpload", "Vui lòng chọn ảnh poster.");
            var validGenreIds = movieService.GetAllGenres().Select(g => g.MA_THELOAI.Trim()).ToList();
            if (selectedTheLoais == null || selectedTheLoais.Length == 0 || selectedTheLoais.Any(id => string.IsNullOrWhiteSpace(id) || !validGenreIds.Contains(id.Trim())))
                ModelState.AddModelError("selectedTheLoais", "Vui lòng chọn ít nhất một thể loại hợp lệ.");
            var validAges = new[] { "P", "T13", "T16", "T18" };

            if (string.IsNullOrWhiteSpace(phim.GIOI_HAN_TUOI) ||
                !validAges.Contains(phim.GIOI_HAN_TUOI.Trim()))
                phim.GIOI_HAN_TUOI = "P";

            var validStatuses = new[]
            {
                 "Đang chiếu", "Sắp chiếu", "Ngừng chiếu"
                  };

            if (string.IsNullOrWhiteSpace(phim.TRANGTHAI) ||
                !validStatuses.Contains(phim.TRANGTHAI.Trim()))
                phim.TRANGTHAI = "Đang chiếu";

            if (ModelState.IsValid)
            {
                phim.MA_PHIM = movieService.GenerateNextMovieId();
                phim.TEN_PHIM = phim.TEN_PHIM.Trim();

                if (fileUpload != null && fileUpload.ContentLength > 0)
                {
                    var fileName = Path.GetFileName(fileUpload.FileName);

                    var path = Path.Combine(
                        Server.MapPath("~/Content/HinhAnh/"), fileName);

                    fileUpload.SaveAs(path);

                    phim.POSTER = fileName;
                }

                int ketQua = api.InsertNewPhim(phim, selectedTheLoais);

                if (ketQua == 1)
                {
                    TempData["Success"] = "Thêm phim thành công!";
                    return RedirectToAction("QuanLyPhim");
                }

                ModelState.AddModelError("", "Thêm phim thất bại!");
            }

            ViewBag.TheLoais = movieService.GetAllGenres();

            return View(phim);
        }


        [HttpGet]
        public ActionResult SuaPhim(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return RedirectToAction("QuanLyPhim");
            }

            var phim = movieService.GetMovieById(id.Trim());

            if (phim == null)
            {
                return HttpNotFound("Không tìm thấy phim cần sửa.");
            }

            ViewBag.Title = "Sửa phim";
            ViewBag.TheLoais = movieService.GetAllGenres();

            ViewBag.SelectedTheLoaiIds = phim.THELOAIs
                .Select(t => t.MA_THELOAI.Trim())
                .ToList();

            return View(phim);
        }

        [HttpPost]
        [ValidateInput(false)]
        [ValidateAntiForgeryToken]
        public ActionResult SuaPhim(PHIM phim,  HttpPostedFileBase fileUpload, string[] selectedTheLoais)
        {
            if (string.IsNullOrWhiteSpace(phim.TEN_PHIM))
                ModelState.AddModelError("TEN_PHIM",
                    "Tên phim không được để trống.");

            if (!phim.THOILUONG.HasValue || phim.THOILUONG.Value <= 0)
                ModelState.AddModelError("THOILUONG",
                    "Thời lượng phim phải lớn hơn 0 phút.");

            if (ModelState.IsValid)
            {
                phim.MA_PHIM = (phim.MA_PHIM ?? "").Trim();
                phim.TEN_PHIM = phim.TEN_PHIM.Trim();

                // Không có ảnh mới thì API giữ nguyên ảnh cũ
                phim.POSTER = null;

                if (fileUpload != null && fileUpload.ContentLength > 0)
                {
                    var fileName = Path.GetFileName(fileUpload.FileName);

                    var path = Path.Combine(
                        Server.MapPath("~/Content/HinhAnh/"), fileName);

                    fileUpload.SaveAs(path);

                    phim.POSTER = fileName;
                }

                // Gọi hàm cập nhật phim bên API
                int ketQua = api.UpdatePhim(phim, selectedTheLoais);

                if (ketQua == 1)
                {
                    TempData["Success"] = "Cập nhật phim thành công!";
                    return RedirectToAction("QuanLyPhim");
                }

                ModelState.AddModelError("", "Cập nhật phim thất bại!");
            }

            ViewBag.TheLoais = movieService.GetAllGenres();

            ViewBag.SelectedTheLoaiIds = selectedTheLoais != null
                ? selectedTheLoais.ToList()
                : new List<string>();

            return View(phim);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XoaPhim(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "Mã phim không hợp lệ.";

                return RedirectToAction("QuanLyPhim");
            }

            // Gọi hàm xóa phim bên API
            int ketQua = api.DeletePhim(id.Trim());

            if (ketQua == 1)
            {
                TempData["Success"] = "Đã chuyển phim sang Ngừng chiếu!";
            }
            else
            {
                TempData["Error"] = "Xóa phim thất bại!";
            }

            return RedirectToAction("QuanLyPhim");
        }

        // ========================= QUẢN LÝ RẠP =========================
        public ActionResult QuanLyRap()
        {
            ViewBag.Title = "Quản lý Rạp chiếu";
            return View(cinemaService.GetAllCinemas());
        }

        public ActionResult ThemRap()
        {
            ViewBag.Title = "Thêm Rạp chiếu";
            return View();
        }

        [HttpPost]
        public ActionResult ThemRap(RAPCHIEU rap)
        {
            if (string.IsNullOrWhiteSpace(rap.TEN_RAP))
                ModelState.AddModelError("TEN_RAP", "Tên rạp không được để trống.");
            if (rap.SO_PHONG_TOIDA.HasValue && rap.SO_PHONG_TOIDA.Value <= 0)
                ModelState.AddModelError("SO_PHONG_TOIDA", "Số phòng tối đa phải lớn hơn 0.");

            if (ModelState.IsValid)
            {
                rap.MA_RAP = cinemaService.GenerateNextCinemaId();
                cinemaService.AddCinema(rap);
                TempData["Success"] = $"Thêm rạp '{rap.TEN_RAP}' thành công!";
                return RedirectToAction("QuanLyRap");
            }
            return View(rap);
        }

        public ActionResult SuaRap(string id)
        {
            ViewBag.Title = "Sửa Rạp chiếu";
            var rap = cinemaService.GetCinemaById(id);
            if (rap == null) return HttpNotFound();
            return View(rap);
        }

        [HttpPost]
        public ActionResult SuaRap(RAPCHIEU rap)
        {
            if (string.IsNullOrWhiteSpace(rap.TEN_RAP))
                ModelState.AddModelError("TEN_RAP", "Tên rạp không được để trống.");
            if (rap.SO_PHONG_TOIDA.HasValue && rap.SO_PHONG_TOIDA.Value <= 0)
                ModelState.AddModelError("SO_PHONG_TOIDA", "Số phòng tối đa phải lớn hơn 0.");

            if (ModelState.IsValid)
            {
                cinemaService.UpdateCinema(rap);
                TempData["Success"] = $"Cập nhật rạp '{rap.TEN_RAP}' thành công!";
                return RedirectToAction("QuanLyRap");
            }
            return View(rap);
        }

        [HttpPost]
        public ActionResult XoaRap(string id)
        {
            if (!cinemaService.CanDeleteCinema(id))
            {
                TempData["Error"] = "Không thể xóa rạp này vì đang có phòng chiếu hoặc nhân viên trực thuộc.";
                return RedirectToAction("QuanLyRap");
            }
            cinemaService.DeleteCinema(id);
            TempData["Success"] = "Đã xóa rạp chiếu thành công!";
            return RedirectToAction("QuanLyRap");
        }

        // ========================= QUẢN LÝ PHÒNG =========================
        public ActionResult QuanLyPhong(string idRap)
        {
            ViewBag.Title = "Quản lý Phòng chiếu";
            var phongs = cinemaService.GetAllRooms(idRap);
            ViewBag.Raps = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP", idRap);
            return View(phongs);
        }

        public ActionResult ThemPhong()
        {
            ViewBag.Title = "Thêm Phòng chiếu";
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP");
            return View();
        }

        [HttpPost]
        public ActionResult ThemPhong(PHONGCHIEU phong)
        {
            if (string.IsNullOrWhiteSpace(phong.TEN_PHONG))
                ModelState.AddModelError("TEN_PHONG", "Tên phòng không được để trống.");
            if (string.IsNullOrWhiteSpace(phong.MA_RAP))
                ModelState.AddModelError("MA_RAP", "Vui lòng chọn rạp chiếu.");
            if (phong.SO_HANG.HasValue && (phong.SO_HANG.Value < 1 || phong.SO_HANG.Value > 15))
                ModelState.AddModelError("SO_HANG", "Số hàng ghế phải từ 1 đến 15.");
            if (phong.SO_COT.HasValue && (phong.SO_COT.Value < 4 || phong.SO_COT.Value > 18))
                ModelState.AddModelError("SO_COT", "Số cột ghế phải từ 4 đến 18.");

            if (ModelState.IsValid)
            {
                phong.MA_PHONG = cinemaService.GenerateNextRoomId();
                cinemaService.AddRoomAndGenerateSeats(phong);
                TempData["Success"] = $"Đã tạo phòng '{phong.TEN_PHONG}' ({phong.SO_HANG}x{phong.SO_COT} ghế) thành công!";
                return RedirectToAction("QuanLyPhong");
            }
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP", phong.MA_RAP);
            return View(phong);
        }

        public ActionResult SuaPhong(string id)
        {
            ViewBag.Title = "Sửa Phòng chiếu";
            var phong = cinemaService.GetRoomById(id);
            if (phong == null) return HttpNotFound();
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP", phong.MA_RAP);
            return View(phong);
        }

        [HttpPost]
        public ActionResult SuaPhong(PHONGCHIEU phong)
        {
            if (string.IsNullOrWhiteSpace(phong.TEN_PHONG))
                ModelState.AddModelError("TEN_PHONG", "Tên phòng không được để trống.");

            if (ModelState.IsValid)
            {
                cinemaService.UpdateRoom(phong);
                TempData["Success"] = $"Cập nhật phòng '{phong.TEN_PHONG}' thành công!";
                return RedirectToAction("QuanLyPhong");
            }
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP", phong.MA_RAP);
            return View(phong);
        }

        [HttpPost]
        public ActionResult XoaPhong(string id)
        {
            if (!cinemaService.CanDeleteRoom(id))
            {
                TempData["Error"] = "Không thể xóa phòng này vì đang có lịch chiếu hoặc vé gắn với ghế của phòng.";
                return RedirectToAction("QuanLyPhong");
            }
            cinemaService.DeleteRoom(id);
            TempData["Success"] = "Đã xóa phòng chiếu thành công!";
            return RedirectToAction("QuanLyPhong");
        }

        // ========================= QUẢN LÝ LỊCH CHIẾU =========================
        public ActionResult QuanLyLichChieu(string maPhim)
        {
            ViewBag.Title = "Quản lý Lịch chiếu";
            var lichchieus = scheduleService.GetAllSchedules(maPhim);
            ViewBag.Phims = new SelectList(movieService.GetAllMovies(), "MA_PHIM", "TEN_PHIM", maPhim);
            return View(lichchieus);
        }

        [HttpGet]
        public JsonResult GetRoomsByCinema(string maRap)
        {
            var rooms = cinemaService.GetAllRooms(maRap)
                .Select(r => new {
                    maPhong = r.MA_PHONG.Trim(),
                    tenPhong = r.TEN_PHONG,
                    tenRap = r.RAPCHIEU != null ? r.RAPCHIEU.TEN_RAP : ""
                })
                .ToList();
            return Json(rooms, JsonRequestBehavior.AllowGet);
        }

        public ActionResult ThemLichChieu()
        {
            ViewBag.Title = "Thêm Lịch chiếu";
            ViewBag.MA_PHIM = new SelectList(movieService.GetAllMovies(), "MA_PHIM", "TEN_PHIM");
            ViewBag.Cinemas = cinemaService.GetAllCinemas();
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP");

            var allRooms = cinemaService.GetAllRooms();
            ViewBag.DanhSachPhong = allRooms;
            ViewBag.MA_PHONG = new SelectList(allRooms.Select(r => new {
                MA_PHONG = r.MA_PHONG.Trim(),
                TEN_PHONG = (r.RAPCHIEU != null ? r.RAPCHIEU.TEN_RAP + " - " : "") + r.TEN_PHONG
            }), "MA_PHONG", "TEN_PHONG");

            ViewBag.MA_KHUNGGIO = new SelectList(scheduleService.GetAllTimeSlots().Select(k => new {
                MA_KHUNGGIO = k.MA_KHUNGGIO.Trim(),
                GIOBATDAU = k.GIOBATDAU.ToString(@"hh\:mm") + " - " + k.GIOKETTHUC.ToString(@"hh\:mm")
            }), "MA_KHUNGGIO", "GIOBATDAU");

            return View();
        }

        [HttpPost]
        public ActionResult ThemLichChieu(LICHCHIEU lichChieu)
        {
            if (lichChieu.GIATVE_PHUTROI.HasValue && lichChieu.GIATVE_PHUTROI.Value < 0)
            {
                TempData["Error"] = "Giá vé phụ trội không được nhỏ hơn 0.";
                ModelState.AddModelError("GIATVE_PHUTROI", "Giá vé phụ trội không hợp lệ.");
            }
            if (ModelState.IsValid)
            {
                if (scheduleService.IsDuplicateSchedule(lichChieu.MA_PHONG, lichChieu.MA_KHUNGGIO, lichChieu.NGAYCHIEU))
                {
                    TempData["Error"] = "Lịch chiếu này bị trùng lặp (Cùng phòng, cùng ngày, cùng khung giờ). Vui lòng chọn lại.";
                }
                else
                {
                    lichChieu.MA_LICHCHIEU = scheduleService.GenerateNextScheduleId();
                    scheduleService.AddSchedule(lichChieu);
                    TempData["Success"] = $"Thêm lịch chiếu {lichChieu.MA_LICHCHIEU} thành công!";
                    return RedirectToAction("QuanLyLichChieu");
                }
            }
            ViewBag.MA_PHIM = new SelectList(movieService.GetAllMovies(), "MA_PHIM", "TEN_PHIM", lichChieu.MA_PHIM);
            ViewBag.Cinemas = cinemaService.GetAllCinemas();
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP");

            var allRooms = cinemaService.GetAllRooms();
            ViewBag.DanhSachPhong = allRooms;
            ViewBag.MA_PHONG = new SelectList(allRooms.Select(r => new {
                MA_PHONG = r.MA_PHONG.Trim(),
                TEN_PHONG = (r.RAPCHIEU != null ? r.RAPCHIEU.TEN_RAP + " - " : "") + r.TEN_PHONG
            }), "MA_PHONG", "TEN_PHONG", lichChieu.MA_PHONG != null ? lichChieu.MA_PHONG.Trim() : null);

            ViewBag.MA_KHUNGGIO = new SelectList(scheduleService.GetAllTimeSlots().Select(k => new {
                MA_KHUNGGIO = k.MA_KHUNGGIO.Trim(),
                GIOBATDAU = k.GIOBATDAU.ToString(@"hh\:mm") + " - " + k.GIOKETTHUC.ToString(@"hh\:mm")
            }), "MA_KHUNGGIO", "GIOBATDAU", lichChieu.MA_KHUNGGIO != null ? lichChieu.MA_KHUNGGIO.Trim() : null);

            return View(lichChieu);
        }

        public ActionResult SuaLichChieu(string id)
        {
            ViewBag.Title = "Sửa Lịch chiếu";
            var lichChieu = scheduleService.GetScheduleById(id);
            if (lichChieu == null) return HttpNotFound();

            ViewBag.MA_PHIM = new SelectList(movieService.GetAllMovies(), "MA_PHIM", "TEN_PHIM", lichChieu.MA_PHIM);

            var room = cinemaService.GetRoomById(lichChieu.MA_PHONG);
            string currentRap = (room != null && room.MA_RAP != null) ? room.MA_RAP.Trim() : null;
            ViewBag.SelectedRap = currentRap;
            ViewBag.Cinemas = cinemaService.GetAllCinemas();
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP", currentRap);

            var allRooms = cinemaService.GetAllRooms();
            ViewBag.DanhSachPhong = allRooms;
            ViewBag.MA_PHONG = new SelectList(allRooms.Select(r => new {
                MA_PHONG = r.MA_PHONG.Trim(),
                TEN_PHONG = (r.RAPCHIEU != null ? r.RAPCHIEU.TEN_RAP + " - " : "") + r.TEN_PHONG
            }), "MA_PHONG", "TEN_PHONG", lichChieu.MA_PHONG != null ? lichChieu.MA_PHONG.Trim() : null);

            ViewBag.MA_KHUNGGIO = new SelectList(scheduleService.GetAllTimeSlots().Select(k => new {
                MA_KHUNGGIO = k.MA_KHUNGGIO.Trim(),
                GIOBATDAU = k.GIOBATDAU.ToString(@"hh\:mm") + " - " + k.GIOKETTHUC.ToString(@"hh\:mm")
            }), "MA_KHUNGGIO", "GIOBATDAU", lichChieu.MA_KHUNGGIO != null ? lichChieu.MA_KHUNGGIO.Trim() : null);

            return View(lichChieu);
        }

        [HttpPost]
        public ActionResult SuaLichChieu(LICHCHIEU lichChieu)
        {
            if (lichChieu.GIATVE_PHUTROI.HasValue && lichChieu.GIATVE_PHUTROI.Value < 0)
            {
                TempData["Error"] = "Giá vé phụ trội không được nhỏ hơn 0.";
                ModelState.AddModelError("GIATVE_PHUTROI", "Giá vé phụ trội không hợp lệ.");
            }
            if (ModelState.IsValid)
            {
                if (scheduleService.IsDuplicateSchedule(lichChieu.MA_PHONG, lichChieu.MA_KHUNGGIO, lichChieu.NGAYCHIEU, lichChieu.MA_LICHCHIEU))
                {
                    TempData["Error"] = "Lịch chiếu cập nhật bị trùng lặp với một suất khác. Vui lòng chọn lại.";
                }
                else
                {
                    scheduleService.UpdateSchedule(lichChieu);
                    TempData["Success"] = "Cập nhật lịch chiếu thành công!";
                    return RedirectToAction("QuanLyLichChieu");
                }
            }
            ViewBag.MA_PHIM = new SelectList(movieService.GetAllMovies(), "MA_PHIM", "TEN_PHIM", lichChieu.MA_PHIM);

            var room = cinemaService.GetRoomById(lichChieu.MA_PHONG);
            string currentRap = (room != null && room.MA_RAP != null) ? room.MA_RAP.Trim() : null;
            ViewBag.SelectedRap = currentRap;
            ViewBag.Cinemas = cinemaService.GetAllCinemas();
            ViewBag.MA_RAP = new SelectList(cinemaService.GetAllCinemas(), "MA_RAP", "TEN_RAP", currentRap);

            var allRooms = cinemaService.GetAllRooms();
            ViewBag.DanhSachPhong = allRooms;
            ViewBag.MA_PHONG = new SelectList(allRooms.Select(r => new {
                MA_PHONG = r.MA_PHONG.Trim(),
                TEN_PHONG = (r.RAPCHIEU != null ? r.RAPCHIEU.TEN_RAP + " - " : "") + r.TEN_PHONG
            }), "MA_PHONG", "TEN_PHONG", lichChieu.MA_PHONG != null ? lichChieu.MA_PHONG.Trim() : null);

            ViewBag.MA_KHUNGGIO = new SelectList(scheduleService.GetAllTimeSlots().Select(k => new {
                MA_KHUNGGIO = k.MA_KHUNGGIO.Trim(),
                GIOBATDAU = k.GIOBATDAU.ToString(@"hh\:mm") + " - " + k.GIOKETTHUC.ToString(@"hh\:mm")
            }), "MA_KHUNGGIO", "GIOBATDAU", lichChieu.MA_KHUNGGIO != null ? lichChieu.MA_KHUNGGIO.Trim() : null);

            return View(lichChieu);
        }

        [HttpPost]
        public ActionResult XoaLichChieu(string id)
        {
            if (!scheduleService.CanDeleteSchedule(id))
            {
                TempData["Error"] = "Không thể xóa lịch chiếu này vì đã có khách hàng đặt vé.";
                return RedirectToAction("QuanLyLichChieu");
            }
            scheduleService.DeleteSchedule(id);
            return RedirectToAction("QuanLyLichChieu");
        }

        // ========================= QUẢN LÝ VÉ =========================
        public ActionResult QuanLyVe(string searchSdt, string searchMaLich)
        {
            ViewBag.Title = "Quản lý Vé";
            ViewBag.searchSdt = searchSdt;
            ViewBag.searchMaLich = searchMaLich;
            return View(ticketService.GetAllTickets(searchSdt, searchMaLich));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CapNhatTrangThaiVe(string id, string status)
        {
            var validStatuses = new[] { "Đã đặt", "Đã thanh toán", "Đã check-in", "Đã hủy" };
            if (string.IsNullOrWhiteSpace(status) || !validStatuses.Contains(status.Trim()))
            {
                TempData["Error"] = "Trạng thái vé không hợp lệ.";
                return RedirectToAction("QuanLyVe");
            }
            var result = ticketService.UpdateTicketStatus(id, status.Trim());
            TempData[result.Success ? "Success" : "Error"] = result.Message;
            return RedirectToAction("QuanLyVe");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XoaVe(string id)
        {
            var result = ticketService.DeleteTicket(id);
            TempData[result.Success ? "Success" : "Error"] = result.Message;
            return RedirectToAction("QuanLyVe");
        }

        // ========================= QUẢN LÝ ĐƠN HÀNG (TIÊU CHÍ BAREM 0.5đ) =========================
        private static string NormalizeOrderSearch(string value)
        {
            var text = (value ?? "").Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            return new string(text.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                .Select(c => c == 'đ' ? 'd' : c).ToArray()).Normalize(System.Text.NormalizationForm.FormC);
        }
        public ActionResult QuanLyDonHang(string search, string trangThaiThanhToan, string trangThaiSoatVe)
        {
            ViewBag.Title = "Quản lý Đơn hàng";
            ViewBag.Search = search;
            ViewBag.TrangThaiThanhToan = trangThaiThanhToan;
            ViewBag.TrangThaiSoatVe = trangThaiSoatVe;

            using (var context = new QL_VEPHIMEntities())
            {
                var query = context.DONHANGs
                    .Include(d => d.KHACHHANG)
                    .Include(d => d.KHACHHANG.TAIKHOAN)
                    .Include(d => d.LICHCHIEU.PHIM)
                    .Include(d => d.LICHCHIEU.KHUNGGIO)
                    .Include(d => d.LICHCHIEU.PHONGCHIEU.RAPCHIEU)
                    .Include(d => d.VEs.Select(v => v.GHE))
                    .Include(d => d.CHITIET_BAPNUOC.Select(c => c.BAPNUOC))
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(trangThaiThanhToan) && trangThaiThanhToan != "TatCa")
                {
                    if (trangThaiThanhToan == "DaThanhToan" || trangThaiThanhToan == "DaHuy")
                        query = query.Where(d => (d.TRANGTHAITHANHTOAN != null && d.TRANGTHAITHANHTOAN.Trim() == trangThaiThanhToan) ||
                            ((d.TRANGTHAITHANHTOAN == null || d.TRANGTHAITHANHTOAN.Trim() == "") && d.TRANGTHAI.Trim() == trangThaiThanhToan));
                    else if (trangThaiThanhToan == "ChuaThanhToan")
                        query = query.Where(d => (d.TRANGTHAITHANHTOAN != null && (d.TRANGTHAITHANHTOAN.Trim() == trangThaiThanhToan || d.TRANGTHAITHANHTOAN.Trim() == "ChoThanhToan")) ||
                            ((d.TRANGTHAITHANHTOAN == null || d.TRANGTHAITHANHTOAN.Trim() == "") && (d.TRANGTHAI.Trim() == "ChoThanhToan" || d.TRANGTHAI.Trim() == "ChuaThanhToan")));
                    else
                        query = query.Where(d => (d.TRANGTHAITHANHTOAN != null && d.TRANGTHAITHANHTOAN.Trim() == trangThaiThanhToan) ||
                            ((d.TRANGTHAITHANHTOAN == null || d.TRANGTHAITHANHTOAN.Trim() == "") && d.TRANGTHAI.Trim() == trangThaiThanhToan));
                }

                if (!string.IsNullOrWhiteSpace(trangThaiSoatVe) && trangThaiSoatVe != "TatCa")
                {
                    if (trangThaiSoatVe == "ChuaSoatVe")
                        query = query.Where(d => d.TRANGTHAISOATVE == null || d.TRANGTHAISOATVE.Trim() != "DaSoatVe");
                    else
                        query = query.Where(d => d.TRANGTHAISOATVE != null && d.TRANGTHAISOATVE.Trim() == trangThaiSoatVe);
                }

                var list = query.OrderByDescending(d => d.NGAYDAT).ToList();
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string keyword = NormalizeOrderSearch(search);
                    list = list.Where(d => NormalizeOrderSearch(d.MA_DONHANG).Contains(keyword)
                        || NormalizeOrderSearch(d.MACHECKIN).Contains(keyword)
                        || NormalizeOrderSearch(d.KHACHHANG != null ? d.KHACHHANG.HOTEN : null).Contains(keyword)
                        || NormalizeOrderSearch(d.KHACHHANG != null ? d.KHACHHANG.SDT : null).Contains(keyword)).ToList();
                }
                return View(list);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CapNhatTrangThaiDonHang(string maDonHang, string trangThaiThanhToan, string trangThaiSoatVe)
        {
            if (string.IsNullOrEmpty(maDonHang)) return RedirectToAction("QuanLyDonHang");

            string cleanId = maDonHang.Trim();
            using (var context = new QL_VEPHIMEntities())
            {
                var donHang = context.DONHANGs
                    .Include(d => d.VEs)
                    .Include(d => d.CHITIET_BAPNUOC)
                    .FirstOrDefault(d => d.MA_DONHANG.Trim() == cleanId);
                if (donHang != null)
                {
                    bool wasPaid = string.Equals(donHang.TRANGTHAI, "DaThanhToan", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(donHang.TRANGTHAITHANHTOAN, "DaThanhToan", StringComparison.OrdinalIgnoreCase);
                    bool wasCancelled = string.Equals(donHang.TRANGTHAI, "DaHuy", StringComparison.OrdinalIgnoreCase);

                    if (!string.IsNullOrEmpty(trangThaiThanhToan))
                    {
                        donHang.TRANGTHAITHANHTOAN = trangThaiThanhToan;
                        if (trangThaiThanhToan == "DaThanhToan")
                        {
                            donHang.TRANGTHAI = "DaThanhToan";
                            foreach (var ve in donHang.VEs)
                            {
                                if (ve.TRANGTHAI != "Đã check-in") ve.TRANGTHAI = "Đã thanh toán";
                            }
                            if (!wasPaid && !string.IsNullOrWhiteSpace(donHang.MA_KHACHHANG))
                            {
                                LoyaltyService.Instance.CongDiemVaXetHang(donHang.MA_KHACHHANG, donHang.TONGTIEN, context);
                            }
                        }
                        else if (trangThaiThanhToan == "DaHuy")
                        {
                            donHang.TRANGTHAI = "DaHuy";
                            foreach (var ve in donHang.VEs)
                            {
                                ve.TRANGTHAI = "Đã hủy";
                            }
                            if (!wasCancelled)
                            {
                                foreach (var ct in donHang.CHITIET_BAPNUOC)
                                {
                                    string spId = (ct.MA_SANPHAM ?? "").Trim();
                                    var sp = context.BAPNUOCs.FirstOrDefault(b => b.MA_SANPHAM.Trim() == spId);
                                    if (sp != null) sp.SOLUONGTON += ct.SOLUONG;
                                }
                                if (!string.IsNullOrWhiteSpace(donHang.MA_KM))
                                {
                                    string kmId = donHang.MA_KM.Trim();
                                    var km = context.KHUYENMAIs.FirstOrDefault(k => k.MA_KM.Trim() == kmId);
                                    if (km != null && km.SO_LUOT_DADUNG > 0) km.SO_LUOT_DADUNG -= 1;
                                }
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(trangThaiSoatVe))
                    {
                        donHang.TRANGTHAISOATVE = trangThaiSoatVe;
                        if (trangThaiSoatVe == "DaSoatVe")
                        {
                            donHang.THOIGIANCHECKIN = DateTime.Now;
                            foreach (var ve in donHang.VEs)
                            {
                                ve.TRANGTHAI = "Đã check-in";
                            }
                        }
                    }

                    context.SaveChanges();
                    TempData["Success"] = $"Đã cập nhật trạng thái đơn hàng #{cleanId} thành công!";
                }
            }
            return RedirectToAction("QuanLyDonHang");
        }

        // ========================= QUẢN LÝ KHÁCH HÀNG =========================
        public ActionResult QuanLyKhachHang()
        {
            ViewBag.Title = "Quản lý Khách hàng";
            return View(customerService.GetAllCustomers());
        }

        public ActionResult ChiTietKhachHang(string id)
        {
            ViewBag.Title = "Chi tiết Khách hàng";
            var kh = customerService.GetCustomerById(id);
            if (kh == null) return HttpNotFound();

            ViewBag.LichSuVe = new BookingService().GetBookingHistory(id); // Inject BookingService maybe, or just instantiate here temporarily.
            return View(kh);
        }

        [HttpPost]
        public ActionResult SuaQuyenKhachHang(string id, string vaiTro)
        {
            customerService.UpdateCustomerRole(id, vaiTro);
            return RedirectToAction("QuanLyKhachHang");
        }

        [HttpPost]
        public ActionResult XoaKhachHang(string id)
        {
            if (!customerService.CanDeleteCustomer(id))
            {
                TempData["Error"] = "Không thể xóa tài khoản này vì là Quản trị viên/Nhân viên hoặc đã có lịch sử đặt vé.";
                return RedirectToAction("QuanLyKhachHang");
            }
            customerService.DeleteCustomer(id);
            TempData["Success"] = "Đã xóa tài khoản khách hàng thành công!";
            return RedirectToAction("QuanLyKhachHang");
        }

        // ========================= QUẢN LÝ KHUNG GIỜ =========================
        public ActionResult QuanLyKhungGio()
        {
            ViewBag.Title = "Quản lý Khung Giờ Chiếu";
            return View(scheduleService.GetAllTimeSlots());
        }

        public ActionResult ThemKhungGio()
        {
            ViewBag.Title = "Thêm Khung Giờ";
            return View();
        }

        [HttpPost]
        public ActionResult ThemKhungGio(string gioBatDau, string gioKetThuc)
        {
            if (TimeSpan.TryParse(gioBatDau, out TimeSpan tsStart) && TimeSpan.TryParse(gioKetThuc, out TimeSpan tsEnd))
            {
                if (tsStart >= tsEnd)
                {
                    TempData["Error"] = "Giờ kết thúc phải lớn hơn giờ bắt đầu.";
                    return View();
                }
                if (scheduleService.IsDuplicateTimeSlot(tsStart, tsEnd))
                {
                    TempData["Error"] = "Khung giờ này đã tồn tại trong hệ thống.";
                    return View();
                }
                scheduleService.AddTimeSlot(gioBatDau, gioKetThuc);
                TempData["Success"] = "Thêm khung giờ thành công!";
                return RedirectToAction("QuanLyKhungGio");
            }
            TempData["Error"] = "Vui lòng nhập đầy đủ và đúng định dạng giờ (HH:mm).";
            return View();
        }

        public ActionResult SuaKhungGio(string id)
        {
            ViewBag.Title = "Sửa Khung Giờ";
            var kg = scheduleService.GetTimeSlotById(id);
            if (kg == null) return HttpNotFound();
            return View(kg);
        }

        [HttpPost]
        public ActionResult SuaKhungGio(string id, string gioBatDau, string gioKetThuc)
        {
            if (TimeSpan.TryParse(gioBatDau, out TimeSpan tsStart) && TimeSpan.TryParse(gioKetThuc, out TimeSpan tsEnd))
            {
                if (tsStart >= tsEnd)
                {
                    TempData["Error"] = "Giờ kết thúc phải lớn hơn giờ bắt đầu.";
                    return RedirectToAction("SuaKhungGio", new { id = id });
                }
                if (scheduleService.IsDuplicateTimeSlot(tsStart, tsEnd, id))
                {
                    TempData["Error"] = "Khung giờ cập nhật bị trùng với khung giờ khác.";
                    return RedirectToAction("SuaKhungGio", new { id = id });
                }
                scheduleService.UpdateTimeSlot(id, gioBatDau, gioKetThuc);
                TempData["Success"] = "Cập nhật khung giờ thành công!";
            }
            else
            {
                TempData["Error"] = "Định dạng giờ không hợp lệ.";
            }
            return RedirectToAction("QuanLyKhungGio");
        }

        [HttpPost]
        public ActionResult XoaKhungGio(string id)
        {
            if (!scheduleService.CanDeleteTimeSlot(id))
            {
                TempData["Error"] = "Không thể xóa khung giờ này vì đang được sử dụng trong lịch chiếu!";
                return RedirectToAction("QuanLyKhungGio");
            }
            scheduleService.DeleteTimeSlot(id);
            TempData["Success"] = "Xóa khung giờ thành công!";
            return RedirectToAction("QuanLyKhungGio");
        }

        // ========================= QUẢN LÝ KHUYẾN MÃI =========================
        public ActionResult QuanLyKhuyenMai()
        {
            ViewBag.Title = "Quản lý Khuyến Mãi";
            return View(promotionService.GetAllPromotions());
        }

        public ActionResult ThemKhuyenMai()
        {
            ViewBag.Title = "Thêm Khuyến Mãi";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ThemKhuyenMai(KHUYENMAI km)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Thông tin không hợp lệ. Vui lòng kiểm tra các trường số và ngày tháng.";
                return View(km);
            }
            km.TEN_KM = (km.TEN_KM ?? "").Trim();
            km.MA_CODE = (km.MA_CODE ?? "").Trim().ToUpperInvariant();
            if (km.TEN_KM.Length > 100 || km.MA_CODE.Length > 20 || (km.MOTA != null && km.MOTA.Length > 200))
            {
                TempData["Error"] = "Tên tối đa 100 ký tự, mã tối đa 20 ký tự và mô tả tối đa 200 ký tự.";
                return View(km);
            }
            if (km.NGAYBATDAU < new DateTime(1753, 1, 1) || km.NGAYKETTHUC < new DateTime(1753, 1, 1))
            {
                TempData["Error"] = "Vui lòng chọn ngày bắt đầu và ngày kết thúc hợp lệ.";
                return View(km);
            }
            if (km.TRANGTHAI != "HoatDong" && km.TRANGTHAI != "TamDung")
            {
                TempData["Error"] = "Vui lòng chọn trạng thái hợp lệ.";
                return View(km);
            }
            if (string.IsNullOrWhiteSpace(km.TEN_KM) || string.IsNullOrWhiteSpace(km.MA_CODE))
            {
                TempData["Error"] = "Vui lòng nhập đầy đủ tên và mã code khuyến mãi.";
                return View(km);
            }
            if (km.GIAMGIA_PHANTRAM < 1 || km.GIAMGIA_PHANTRAM > 100)
            {
                TempData["Error"] = "Phần trăm giảm giá phải từ 1% đến 100%.";
                return View(km);
            }
            if (km.NGAYBATDAU > km.NGAYKETTHUC)
            {
                TempData["Error"] = "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.";
                return View(km);
            }
            if (km.GIAMGIA_TOIDA.HasValue && km.GIAMGIA_TOIDA.Value < 0)
            {
                TempData["Error"] = "Mức giảm tối đa không được âm.";
                return View(km);
            }
            if (km.SO_LUOT_TOIDA.HasValue && km.SO_LUOT_TOIDA.Value <= 0)
            {
                TempData["Error"] = "Số lượt sử dụng tối đa phải lớn hơn 0.";
                return View(km);
            }
            if (promotionService.IsCodeExists(km.MA_CODE))
            {
                TempData["Error"] = "Mã code khuyến mãi đã tồn tại!";
                return View(km);
            }

            km.MA_KM = promotionService.GenerateNextPromotionId();
            promotionService.AddPromotion(km);
            TempData["Success"] = "Thêm khuyến mãi thành công!";
            return RedirectToAction("QuanLyKhuyenMai");
        }

        public ActionResult SuaKhuyenMai(string id)
        {
            ViewBag.Title = "Sửa Khuyến Mãi";
            var km = promotionService.GetPromotionById(id);
            if (km == null) return HttpNotFound();
            return View(km);
        }

        [HttpPost]
        public ActionResult SuaKhuyenMai(KHUYENMAI km)
        {
            if (string.IsNullOrWhiteSpace(km.TEN_KM) || string.IsNullOrWhiteSpace(km.MA_CODE))
            {
                TempData["Error"] = "Vui lòng nhập đầy đủ tên và mã code khuyến mãi.";
                return View(km);
            }
            if (km.GIAMGIA_PHANTRAM < 1 || km.GIAMGIA_PHANTRAM > 100)
            {
                TempData["Error"] = "Phần trăm giảm giá phải từ 1% đến 100%.";
                return View(km);
            }
            if (km.NGAYBATDAU > km.NGAYKETTHUC)
            {
                TempData["Error"] = "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.";
                return View(km);
            }
            if (promotionService.IsCodeExists(km.MA_CODE, km.MA_KM))
            {
                TempData["Error"] = "Mã code khuyến mãi đã tồn tại!";
                return View(km);
            }

            promotionService.UpdatePromotion(km);
            TempData["Success"] = "Cập nhật khuyến mãi thành công!";
            return RedirectToAction("QuanLyKhuyenMai");
        }

        [HttpPost]
        public ActionResult XoaKhuyenMai(string id)
        {
            if (!promotionService.CanDeletePromotion(id))
            {
                TempData["Error"] = "Không thể xóa mã khuyến mãi này vì đã có đơn hàng sử dụng. Bạn hãy chuyển sang trạng thái 'Tạm dừng' hoặc 'Hết hạn'.";
                return RedirectToAction("QuanLyKhuyenMai");
            }
            promotionService.DeletePromotion(id);
            TempData["Success"] = "Xóa khuyến mãi thành công!";
            return RedirectToAction("QuanLyKhuyenMai");
        }

        [HttpPost]
        [AllowAnonymous]
        public JsonResult KiemTraKhuyenMai(string maCode, decimal tongTien)
        {
            if (string.IsNullOrEmpty(maCode))
                return Json(new { success = false, message = "Vui lòng nhập mã khuyến mãi." });

            var km = promotionService.ValidatePromotionCode(maCode);
            if (km == null)
                return Json(new { success = false, message = "Mã khuyến mãi không hợp lệ hoặc đã hết hạn." });

            if (km.SO_LUOT_TOIDA.HasValue && km.SO_LUOT_DADUNG >= km.SO_LUOT_TOIDA.Value)
                return Json(new { success = false, message = "Mã khuyến mãi đã hết lượt sử dụng." });

            decimal soTienGiam = tongTien * km.GIAMGIA_PHANTRAM / 100m;
            if (km.GIAMGIA_TOIDA.HasValue && soTienGiam > km.GIAMGIA_TOIDA.Value)
                soTienGiam = km.GIAMGIA_TOIDA.Value;

            decimal tongSauGiam = tongTien - soTienGiam;

            return Json(new
            {
                success = true,
                maKm = km.MA_KM,
                tenKm = km.TEN_KM,
                phantram = km.GIAMGIA_PHANTRAM,
                soTienGiam = soTienGiam,
                tongSauGiam = tongSauGiam,
                message = $"Áp dụng thành công! Giảm {km.GIAMGIA_PHANTRAM}% (-{soTienGiam:0,0}đ)"
            });
        }

        // ========================= QUẢN LÝ LOẠI GHẾ =========================
        public ActionResult QuanLyLoaiGhe()
        {
            ViewBag.Title = "Quản lý Loại ghế";
            return View(cinemaService.GetAllSeatTypes());
        }

        public ActionResult ThemLoaiGhe()
        {
            ViewBag.Title = "Thêm Loại ghế";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ThemLoaiGhe(LOAIGHE loaiGhe)
        {
            var validSeatTypeNames = new[] { "Thường", "VIP", "Đôi" };
            if (string.IsNullOrWhiteSpace(loaiGhe.TEN_LOAIGHE) || !validSeatTypeNames.Contains(loaiGhe.TEN_LOAIGHE.Trim()))
            {
                ModelState.AddModelError("TEN_LOAIGHE", "Tên loại ghế theo chuẩn CSDL chỉ hỗ trợ: Thường, VIP hoặc Đôi.");
            }
            if (loaiGhe.GIATVE < 0)
            {
                ModelState.AddModelError("GIATVE", "Giá vé không được nhỏ hơn 0.");
            }
            if (ModelState.IsValid)
            {
                if (cinemaService.IsSeatTypeNameExists(loaiGhe.TEN_LOAIGHE))
                {
                    ModelState.AddModelError("TEN_LOAIGHE", "Tên loại ghế đã tồn tại. Vui lòng nhập tên khác.");
                    return View(loaiGhe);
                }

                try
                {
                    loaiGhe.MA_LOAIGHE = cinemaService.GenerateNextSeatTypeId();
                    cinemaService.AddSeatType(loaiGhe);
                    TempData["Success"] = "Thêm loại ghế thành công!";
                    return RedirectToAction("QuanLyLoaiGhe");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = "Không thể thêm loại ghế: " + ex.Message;
                    return View(loaiGhe);
                }
            }
            return View(loaiGhe);
        }

        public ActionResult SuaLoaiGhe(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "Mã loại ghế không hợp lệ.";
                return RedirectToAction("QuanLyLoaiGhe");
            }
            var loaiGhe = cinemaService.GetSeatTypeById(id.Trim());
            if (loaiGhe == null)
            {
                TempData["Error"] = "Không tìm thấy loại ghế cần sửa.";
                return RedirectToAction("QuanLyLoaiGhe");
            }
            return View(loaiGhe);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SuaLoaiGhe(LOAIGHE loaiGhe)
        {
            var validSeatTypeNames = new[] { "Thường", "VIP", "Đôi" };
            if (string.IsNullOrWhiteSpace(loaiGhe.TEN_LOAIGHE) || !validSeatTypeNames.Contains(loaiGhe.TEN_LOAIGHE.Trim()))
            {
                ModelState.AddModelError("TEN_LOAIGHE", "Tên loại ghế theo chuẩn CSDL chỉ hỗ trợ: Thường, VIP hoặc Đôi.");
            }
            if (loaiGhe.GIATVE < 0)
            {
                ModelState.AddModelError("GIATVE", "Giá vé không được nhỏ hơn 0.");
            }
            if (ModelState.IsValid)
            {
                if (cinemaService.IsSeatTypeNameExists(loaiGhe.TEN_LOAIGHE, loaiGhe.MA_LOAIGHE))
                {
                    ModelState.AddModelError("TEN_LOAIGHE", "Tên loại ghế đã tồn tại. Vui lòng chọn tên khác.");
                    return View(loaiGhe);
                }
                try
                {
                    cinemaService.UpdateSeatType(loaiGhe);
                    TempData["Success"] = "Cập nhật loại ghế thành công!";
                    return RedirectToAction("QuanLyLoaiGhe");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = "Không thể cập nhật loại ghế: " + ex.Message;
                    return View(loaiGhe);
                }
            }
            return View(loaiGhe);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XoaLoaiGhe(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "Mã loại ghế không hợp lệ.";
                return RedirectToAction("QuanLyLoaiGhe");
            }

            string cleanId = id.Trim();
            var lg = cinemaService.GetSeatTypeById(cleanId);
            if (lg == null)
            {
                TempData["Error"] = "Không tìm thấy loại ghế cần xóa.";
                return RedirectToAction("QuanLyLoaiGhe");
            }

            if (!cinemaService.CanDeleteSeatType(cleanId))
            {
                TempData["Error"] = $"Loại ghế \"{lg.TEN_LOAIGHE.Trim()}\" ({cleanId}) đang được gán cho ghế trong phòng chiếu, không thể xóa.";
                return RedirectToAction("QuanLyLoaiGhe");
            }

            try
            {
                cinemaService.DeleteSeatType(cleanId);
                TempData["Success"] = $"Đã xóa loại ghế \"{lg.TEN_LOAIGHE.Trim()}\" ({cleanId}) thành công!";
            }
            catch (Exception)
            {
                TempData["Error"] = $"Không thể xóa loại ghế \"{lg.TEN_LOAIGHE.Trim()}\" do đang có dữ liệu ràng buộc liên quan.";
            }
            return RedirectToAction("QuanLyLoaiGhe");
        }

        // ========================= QUẢN LÝ THỂ LOẠI =========================
        public ActionResult QuanLyTheLoai()
        {
            ViewBag.Title = "Quản lý Thể loại phim";
            using (var context = new QL_VEPHIMEntities())
            {
                var list = context.THELOAIs.Include(t => t.PHIMs).OrderBy(t => t.TEN_THELOAI).ToList();
                return View(list);
            }
        }

        public ActionResult ThemTheLoai()
        {
            ViewBag.Title = "Thêm Thể loại phim";
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ThemTheLoai(THELOAI theLoai)
        {
            if (ModelState.IsValid)
            {
                if (movieService.IsGenreNameExists(theLoai.TEN_THELOAI))
                {
                    ModelState.AddModelError("TEN_THELOAI", "Tên thể loại đã tồn tại. Vui lòng nhập tên khác.");
                    return View(theLoai);
                }

                theLoai.MA_THELOAI = movieService.GenerateNextGenreId();
                movieService.AddGenre(theLoai);
                return RedirectToAction("QuanLyTheLoai");
            }
            return View(theLoai);
        }

        public ActionResult SuaTheLoai(string id)
        {
            ViewBag.Title = "Sửa Thể loại phim";
            var theLoai = movieService.GetGenreById(id);
            if (theLoai == null) return HttpNotFound();
            return View(theLoai);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SuaTheLoai(THELOAI theLoai)
        {
            if (ModelState.IsValid)
            {
                if (movieService.IsGenreNameExists(theLoai.TEN_THELOAI, theLoai.MA_THELOAI))
                {
                    ModelState.AddModelError("TEN_THELOAI", "Tên thể loại đã tồn tại. Vui lòng nhập tên khác.");
                    return View(theLoai);
                }

                movieService.UpdateGenre(theLoai);
                return RedirectToAction("QuanLyTheLoai");
            }
            return View(theLoai);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XoaTheLoai(string id)
        {
            if (string.IsNullOrEmpty(id)) return RedirectToAction("QuanLyTheLoai");
            string cleanId = id.Trim();
            using (var context = new QL_VEPHIMEntities())
            {
                var tl = context.THELOAIs.Include(t => t.PHIMs).FirstOrDefault(t => t.MA_THELOAI.Trim() == cleanId);
                if (tl != null)
                {
                    if (tl.PHIMs.Any())
                    {
                        TempData["Error"] = $"Không thể xóa thể loại '{tl.TEN_THELOAI}' vì hiện có {tl.PHIMs.Count} bộ phim đang liên kết. Vui lòng chuyển thể loại cho các phim trước khi xóa!";
                        return RedirectToAction("QuanLyTheLoai");
                    }
                    context.THELOAIs.Remove(tl);
                    context.SaveChanges();
                    TempData["Success"] = $"Đã xóa thành công thể loại '{tl.TEN_THELOAI}'.";
                }
            }
            return RedirectToAction("QuanLyTheLoai");
        }

        #region QUAN LY BAP NUOC (F&B CONCESSIONS)

        public ActionResult QuanLyBapNuoc(string phanLoai, string search)
        {
            ViewBag.CurrentPhanLoai = string.IsNullOrEmpty(phanLoai) ? "TatCa" : phanLoai;
            ViewBag.CurrentSearch = search;
            var list = _fnBService.GetAll(phanLoai, search, onlyActive: false);
            return View(list);
        }

        public ActionResult ThemBapNuoc()
        {
            var model = new BAPNUOC
            {
                PHANLOAI = "Combo",
                TRANGTHAI = "DangBan",
                GIABAN = 79000,
                SOLUONGTON = 100
            };
            ViewBag.AutoCode = _fnBService.GenerateNewCode("Combo");
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ThemBapNuoc(BAPNUOC model, HttpPostedFileBase hinhAnhFile)
        {
            string uploadPath = Server.MapPath("~/Content/img/fnb/");
            if (_fnBService.Create(model, hinhAnhFile, uploadPath, out string error))
            {
                TempData["Success"] = "Thêm sản phẩm bắp nước thành công!";
                return RedirectToAction("QuanLyBapNuoc");
            }
            TempData["Error"] = error;
            ViewBag.AutoCode = _fnBService.GenerateNewCode(model.PHANLOAI);
            return View(model);
        }

        public ActionResult SuaBapNuoc(string id)
        {
            var item = _fnBService.GetById(id);
            if (item == null) return HttpNotFound();
            return View(item);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SuaBapNuoc(BAPNUOC model, HttpPostedFileBase hinhAnhFile)
        {
            string uploadPath = Server.MapPath("~/Content/img/fnb/");
            if (_fnBService.Update(model, hinhAnhFile, uploadPath, out string error))
            {
                TempData["Success"] = "Cập nhật sản phẩm thành công!";
                return RedirectToAction("QuanLyBapNuoc");
            }
            TempData["Error"] = error;
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XoaBapNuoc(string id)
        {
            if (_fnBService.Delete(id, out string actionMsg, out string error))
            {
                TempData["Success"] = actionMsg;
            }
            else
            {
                TempData["Error"] = error;
            }
            return RedirectToAction("QuanLyBapNuoc");
        }

        [HttpPost]
        public JsonResult CapNhatTrangThaiBapNuoc(string id, string status)
        {
            if (string.IsNullOrEmpty(id)) return Json(new { success = false, message = "Mã sản phẩm không hợp lệ." });
            using (var db = new QL_VEPHIMEntities())
            {
                string pId = id.Trim();
                var p = db.BAPNUOCs.FirstOrDefault(b => b.MA_SANPHAM.Trim() == pId);
                if (p == null) return Json(new { success = false, message = "Không tìm thấy sản phẩm." });
                p.TRANGTHAI = status == "DangBan" ? "DangBan" : "NgungBan";
                db.SaveChanges();
                return Json(new { success = true, newStatus = p.TRANGTHAI });
            }
        }

        #endregion

        #region QUAN LY NHAN VIEN & PHAN QUYEN

        private void PopulateStaffDropdowns(QL_VEPHIMEntities db, string selectedRap = null, string selectedVaiTro = null, bool asSelectList = true)
        {
            var raps = db.RAPCHIEUx.OrderBy(r => r.TEN_RAP).ToList();
            var vaiTros = db.VAITROes.OrderBy(v => v.TEN_VAITRO).ToList();

            if (asSelectList)
            {
                ViewBag.DanhSachRap = new SelectList(raps, "MA_RAP", "TEN_RAP", !string.IsNullOrWhiteSpace(selectedRap) ? selectedRap.Trim() : null);
                ViewBag.DanhSachVaiTro = new SelectList(vaiTros, "MA_VAITRO", "TEN_VAITRO", !string.IsNullOrWhiteSpace(selectedVaiTro) ? selectedVaiTro.Trim() : null);
            }
            else
            {
                ViewBag.DanhSachRap = raps;
                ViewBag.DanhSachVaiTro = vaiTros;
            }
            ViewBag.RapList = raps;
        }

        public ActionResult QuanLyNhanVien(string search, string tuKhoa, string maRap, string vaiTro)
        {
            using (var db = new QL_VEPHIMEntities())
            {
                var query = db.NHANVIENs
                    .Include(n => n.TAIKHOAN)
                    .Include(n => n.TAIKHOAN.VAITROes)
                    .Include(n => n.RAPCHIEU)
                    .AsQueryable();

                string rawKeyword = !string.IsNullOrWhiteSpace(search) ? search : tuKhoa;
                string keyword = !string.IsNullOrWhiteSpace(rawKeyword) ? rawKeyword.Trim() : null;
                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    string tk = keyword.ToLower();
                    query = query.Where(n => n.MA_NHANVIEN.ToLower().Contains(tk)
                        || (n.TAIKHOAN != null && n.TAIKHOAN.HOTEN != null && n.TAIKHOAN.HOTEN.ToLower().Contains(tk))
                        || (n.TAIKHOAN != null && n.TAIKHOAN.SDT != null && n.TAIKHOAN.SDT.Contains(tk))
                        || (n.TAIKHOAN != null && n.TAIKHOAN.EMAIL != null && n.TAIKHOAN.EMAIL.ToLower().Contains(tk)));
                }

                if (!string.IsNullOrWhiteSpace(maRap))
                {
                    string r = maRap.Trim();
                    query = query.Where(n => n.MA_RAP.Trim() == r);
                }

                if (!string.IsNullOrWhiteSpace(vaiTro))
                {
                    string vt = vaiTro.Trim();
                    query = query.Where(n => n.TAIKHOAN.VAITROes.Any(v => v.MA_VAITRO.Trim() == vt || v.TEN_VAITRO.Trim() == vt));
                }

                ViewBag.Search = keyword;
                ViewBag.TuKhoa = keyword;
                ViewBag.MaRap = !string.IsNullOrWhiteSpace(maRap) ? maRap.Trim() : null;
                ViewBag.VaiTro = !string.IsNullOrWhiteSpace(vaiTro) ? vaiTro.Trim() : null;
                PopulateStaffDropdowns(db, maRap, vaiTro, asSelectList: false);

                return View(query.OrderByDescending(n => n.TAIKHOAN.NGAYTAO).ToList());
            }
        }

        public ActionResult ThemNhanVien()
        {
            using (var db = new QL_VEPHIMEntities())
            {
                PopulateStaffDropdowns(db, null, "NHANVIEN", asSelectList: true);
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ThemNhanVien(string hoTen, string sdt, string email, string matKhau, string maRap, string maVaiTro, string vaiTro, decimal? luong)
        {
            using (var db = new QL_VEPHIMEntities())
            {
                string sdtTrim = !string.IsNullOrWhiteSpace(sdt) ? sdt.Trim() : "";
                string rawRole = !string.IsNullOrWhiteSpace(maVaiTro) ? maVaiTro : vaiTro;
                string targetRole = !string.IsNullOrWhiteSpace(rawRole) ? rawRole.Trim().ToUpperInvariant() : "NHANVIEN";

                if (!string.IsNullOrEmpty(sdtTrim) && db.TAIKHOANs.Any(t => t.SDT.Trim() == sdtTrim))
                {
                    TempData["Error"] = "Số điện thoại này đã được sử dụng cho một tài khoản khác trong hệ thống.";
                    PopulateStaffDropdowns(db, maRap, targetRole, asSelectList: true);
                    return View();
                }

                if (luong.HasValue && luong.Value < 0)
                {
                    TempData["Error"] = "Mức lương cơ bản không thể là số âm.";
                    PopulateStaffDropdowns(db, maRap, targetRole, asSelectList: true);
                    return View();
                }

                var allNvIds = db.NHANVIENs.Select(n => n.MA_NHANVIEN).ToList();
                int maxId = 0;
                foreach (var id in allNvIds)
                {
                    if (!string.IsNullOrEmpty(id) && id.Trim().StartsWith("NV") && int.TryParse(id.Trim().Substring(2), out int cId))
                    {
                        if (cId > maxId) maxId = cId;
                    }
                }
                string newMaNv = "NV" + (maxId + 1).ToString("D3");

                string rawPass = string.IsNullOrWhiteSpace(matKhau) ? "123456" : matKhau.Trim();
                string hashedPass = PasswordHelper.HashPassword(rawPass);

                var tk = new TAIKHOAN
                {
                    MA_TAIKHOAN = newMaNv,
                    HOTEN = !string.IsNullOrWhiteSpace(hoTen) ? hoTen.Trim() : "Nhân viên mới",
                    SDT = sdtTrim,
                    EMAIL = !string.IsNullOrWhiteSpace(email) ? email.Trim() : null,
                    MATKHAU = hashedPass,
                    NGAYTAO = DateTime.Now,
                    TRANGTHAI = "HoatDong"
                };

                var roleObj = db.VAITROes.FirstOrDefault(v => v.MA_VAITRO.Trim() == targetRole || v.TEN_VAITRO.Trim() == targetRole);
                if (roleObj == null)
                {
                    roleObj = new VAITRO { MA_VAITRO = targetRole, TEN_VAITRO = targetRole };
                    db.VAITROes.Add(roleObj);
                }
                tk.VAITROes.Add(roleObj);
                db.TAIKHOANs.Add(tk);

                var nv = new NHANVIEN
                {
                    MA_NHANVIEN = newMaNv,
                    LUONG = (luong.HasValue && luong.Value >= 0) ? luong.Value : 6500000m,
                    MA_RAP = string.IsNullOrWhiteSpace(maRap) ? db.RAPCHIEUx.Select(r => r.MA_RAP).FirstOrDefault() : maRap.Trim(),
                    NGAYVAOLAM = DateTime.Now
                };
                db.NHANVIENs.Add(nv);

                try
                {
                    db.SaveChanges();
                    TempData["Success"] = $"Thêm nhân viên [{newMaNv} - {tk.HOTEN}] thành công!";
                    return RedirectToAction("QuanLyNhanVien");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = "Lỗi khi lưu dữ liệu: " + ex.Message;
                    PopulateStaffDropdowns(db, maRap, targetRole, asSelectList: true);
                    return View();
                }
            }
        }

        public ActionResult SuaNhanVien(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return HttpNotFound();
            using (var db = new QL_VEPHIMEntities())
            {
                string trimmed = id.Trim();
                var nv = db.NHANVIENs
                    .Include(n => n.TAIKHOAN.VAITROes)
                    .Include(n => n.RAPCHIEU)
                    .FirstOrDefault(n => n.MA_NHANVIEN.Trim() == trimmed);

                if (nv == null) return HttpNotFound();

                string currentRole = (nv.TAIKHOAN != null && nv.TAIKHOAN.VAITROes != null)
                    ? (nv.TAIKHOAN.VAITROes.Select(v => v.MA_VAITRO.Trim()).FirstOrDefault() ?? "NHANVIEN")
                    : "NHANVIEN";
                PopulateStaffDropdowns(db, nv.MA_RAP != null ? nv.MA_RAP.Trim() : null, currentRole, asSelectList: true);
                return View(nv);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SuaNhanVien(
            string id,
            string maNhanVien,
            string hoTen,
            string sdt,
            string email,
            string matKhauMoi,
            string maRap,
            string maVaiTro,
            string vaiTro,
            string trangThai,
            decimal? luong)
        {
            string rawTargetId = !string.IsNullOrWhiteSpace(id) ? id : maNhanVien;
            string targetId = !string.IsNullOrWhiteSpace(rawTargetId) ? rawTargetId.Trim() : null;
            if (string.IsNullOrWhiteSpace(targetId)) return HttpNotFound();

            using (var db = new QL_VEPHIMEntities())
            {
                var nv = db.NHANVIENs
                    .Include(n => n.TAIKHOAN.VAITROes)
                    .Include(n => n.RAPCHIEU)
                    .FirstOrDefault(n => n.MA_NHANVIEN.Trim() == targetId);

                if (nv == null) return HttpNotFound();

                string rawRole = !string.IsNullOrWhiteSpace(maVaiTro) ? maVaiTro : vaiTro;
                string targetRole = !string.IsNullOrWhiteSpace(rawRole) ? rawRole.Trim().ToUpperInvariant() : null;
                string sdtTrim = !string.IsNullOrWhiteSpace(sdt) ? sdt.Trim() : "";

                // Kiểm tra trùng lặp số điện thoại với tài khoản khác
                if (!string.IsNullOrEmpty(sdtTrim) && db.TAIKHOANs.Any(t => t.SDT.Trim() == sdtTrim && t.MA_TAIKHOAN.Trim() != targetId))
                {
                    TempData["Error"] = "Số điện thoại này đã được sử dụng cho một tài khoản khác trong hệ thống.";
                    PopulateStaffDropdowns(db, maRap, targetRole, asSelectList: true);
                    return View(nv);
                }

                // Kiểm tra mức lương không âm
                if (luong.HasValue && luong.Value < 0)
                {
                    TempData["Error"] = "Mức lương cơ bản không thể là số âm.";
                    PopulateStaffDropdowns(db, maRap, targetRole, asSelectList: true);
                    return View(nv);
                }

                if (nv.TAIKHOAN != null)
                {
                    if (!string.IsNullOrWhiteSpace(hoTen))
                    {
                        nv.TAIKHOAN.HOTEN = hoTen.Trim();
                    }
                    if (!string.IsNullOrWhiteSpace(sdtTrim))
                    {
                        nv.TAIKHOAN.SDT = sdtTrim;
                    }
                    nv.TAIKHOAN.EMAIL = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

                    if (!string.IsNullOrWhiteSpace(trangThai))
                    {
                        nv.TAIKHOAN.TRANGTHAI = trangThai.Trim().Equals("Khoa", StringComparison.OrdinalIgnoreCase) ? "Khoa" : "HoatDong";
                    }

                    if (!string.IsNullOrWhiteSpace(matKhauMoi))
                    {
                        nv.TAIKHOAN.MATKHAU = PasswordHelper.HashPassword(matKhauMoi.Trim());
                    }

                    if (!string.IsNullOrWhiteSpace(targetRole))
                    {
                        var roleObj = db.VAITROes.FirstOrDefault(v => v.MA_VAITRO.Trim() == targetRole || v.TEN_VAITRO.Trim() == targetRole);
                        if (roleObj == null)
                        {
                            roleObj = new VAITRO { MA_VAITRO = targetRole, TEN_VAITRO = targetRole };
                            db.VAITROes.Add(roleObj);
                        }
                        nv.TAIKHOAN.VAITROes.Clear();
                        nv.TAIKHOAN.VAITROes.Add(roleObj);
                    }
                }

                if (luong.HasValue && luong.Value >= 0)
                {
                    nv.LUONG = luong.Value;
                }

                if (!string.IsNullOrWhiteSpace(maRap))
                {
                    nv.MA_RAP = maRap.Trim();
                }

                try
                {
                    db.SaveChanges();
                    TempData["Success"] = $"Cập nhật hồ sơ nhân viên [{targetId} - {(nv.TAIKHOAN != null ? nv.TAIKHOAN.HOTEN : "")}] thành công!";
                    return RedirectToAction("QuanLyNhanVien");
                }
                catch (Exception ex)
                {
                    TempData["Error"] = "Lỗi khi lưu dữ liệu cập nhật: " + ex.Message;
                    PopulateStaffDropdowns(db, maRap, targetRole, asSelectList: true);
                    return View(nv);
                }
            }
        }

        [HttpPost]
        public JsonResult DoiTrangThaiNhanVien(string id)
        {
            if (string.IsNullOrEmpty(id)) return Json(new { success = false, message = "Mã nhân viên không hợp lệ." });
            using (var db = new QL_VEPHIMEntities())
            {
                string trimmed = id.Trim();
                var nv = db.NHANVIENs.Include(n => n.TAIKHOAN).FirstOrDefault(n => n.MA_NHANVIEN.Trim() == trimmed);
                if (nv == null || nv.TAIKHOAN == null) return Json(new { success = false, message = "Không tìm thấy hồ sơ nhân viên." });

                string currentStatus = nv.TAIKHOAN.TRANGTHAI != null ? nv.TAIKHOAN.TRANGTHAI.Trim() : "HoatDong";
                string newStatus = (currentStatus == "HoatDong") ? "Khoa" : "HoatDong";
                nv.TAIKHOAN.TRANGTHAI = newStatus;
                db.SaveChanges();

                return Json(new { success = true, newStatus = newStatus, message = $"Đã {(newStatus == "HoatDong" ? "kích hoạt" : "khóa")} tài khoản [{trimmed}]." });
            }
        }

        public ActionResult ChiTietNhanVien(string id)
        {
            if (string.IsNullOrEmpty(id)) return HttpNotFound();
            using (var db = new QL_VEPHIMEntities())
            {
                string trimmed = id.Trim();
                var nv = db.NHANVIENs
                    .Include(n => n.TAIKHOAN)
                    .Include(n => n.TAIKHOAN.VAITROes)
                    .Include(n => n.RAPCHIEU)
                    .FirstOrDefault(n => n.MA_NHANVIEN.Trim() == trimmed);

                if (nv == null) return HttpNotFound();

                var donQuay = db.DONHANGs
                    .Include(d => d.LICHCHIEU.PHIM)
                    .Include(d => d.LICHCHIEU.KHUNGGIO)
                    .Include(d => d.VEs)
                    .Where(d => d.MA_NHANVIEN.Trim() == trimmed)
                    .OrderByDescending(d => d.NGAYDAT)
                    .Take(50)
                    .ToList();

                var donSoatVe = db.DONHANGs
                    .Include(d => d.LICHCHIEU.PHIM)
                    .Include(d => d.LICHCHIEU.PHONGCHIEU)
                    .Include(d => d.VEs.Select(v => v.GHE))
                    .Include(d => d.KHACHHANG.TAIKHOAN)
                    .Where(d => d.MANV_SOATVE.Trim() == trimmed)
                    .OrderByDescending(d => d.THOIGIANCHECKIN)
                    .Take(50)
                    .ToList();

                ViewBag.DonQuay = donQuay;
                ViewBag.DonSoatVe = donSoatVe;
                ViewBag.TongDoanhThu = donQuay.Where(d => d.TRANGTHAI == "DaThanhToan").Select(d => (decimal?)d.TONGTIEN).Sum() ?? 0m;
                ViewBag.TongVeDaSoat = donSoatVe.SelectMany(d => d.VEs).Count();

                return View(nv);
            }
        }

        #endregion

        #region QUAN LY DANH GIA PHIM

        public ActionResult QuanLyDanhGia(string maPhim, string trangThai)
        {
            using (var db = new QL_VEPHIMEntities())
            {
                var query = db.DANHGIAs
                    .Include(d => d.PHIM)
                    .Include(d => d.KHACHHANG.TAIKHOAN)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(maPhim))
                {
                    string pId = maPhim.Trim();
                    query = query.Where(d => d.MA_PHIM.Trim() == pId);
                }

                if (!string.IsNullOrEmpty(trangThai))
                {
                    string st = trangThai.Trim();
                    query = query.Where(d => d.TRANGTHAI == st);
                }

                ViewBag.PhimList = db.PHIMs.OrderBy(p => p.TEN_PHIM).ToList();
                ViewBag.SelectedPhim = maPhim;
                ViewBag.SelectedTrangThai = trangThai;

                return View(query.OrderByDescending(d => d.NGAYDANHGIA).ToList());
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult DoiTrangThaiDanhGia(string maDanhGia)
        {
            if (string.IsNullOrEmpty(maDanhGia))
            {
                return RedirectToAction("QuanLyDanhGia");
            }

            using (var db = new QL_VEPHIMEntities())
            {
                string id = maDanhGia.Trim();
                var dg = db.DANHGIAs.FirstOrDefault(d => d.MA_DANHGIA.Trim() == id);
                if (dg != null)
                {
                    dg.TRANGTHAI = dg.TRANGTHAI == "HienThi" ? "An" : "HienThi";
                    db.SaveChanges();
                    TempData["Success"] = "Đã cập nhật trạng thái hiển thị đánh giá thành công!";
                }
            }

            return RedirectToAction("QuanLyDanhGia");
        }

        #endregion

    }
}
