using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Web.Mvc;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;
using DoAn_QuanLyVeXemPhimTrucTiep.Services;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Controllers
{
    public class GioHangController : Controller
    {
        private QL_VEPHIMEntities db = new QL_VEPHIMEntities();

        #region HELPER SESSION GIỎ HÀNG

        private string GetCurrentUserId()
        {
            var maTk = Session["MaTaiKhoan"] as string;
            if (!string.IsNullOrWhiteSpace(maTk)) return maTk.Trim();
            var kh = Session["KhachHang"] as KHACHHANG;
            if (kh != null && !string.IsNullOrWhiteSpace(kh.MA_KHACHHANG)) return kh.MA_KHACHHANG.Trim();
            return null;
        }

        private void PersistCart(List<GioHangItem> gioHang)
        {
            string userId = GetCurrentUserId();
            if (!string.IsNullOrEmpty(userId))
            {
                CartPersistenceService.SaveCart(userId, gioHang);
            }
        }

        /// <summary>
        /// Lấy danh sách sản phẩm trong giỏ hàng từ Session (tự động khôi phục từ bộ nhớ bền vững theo tài khoản nếu đã đăng nhập).
        /// </summary>
        public List<GioHangItem> GetGioHang()
        {
            var gioHang = Session["GioHang"] as List<GioHangItem>;
            if (gioHang == null)
            {
                string userId = GetCurrentUserId();
                gioHang = !string.IsNullOrEmpty(userId)
                    ? CartPersistenceService.LoadCart(userId)
                    : new List<GioHangItem>();

                // Tự động loại bỏ vé của những ghế đã có người khác mua trong lúc khách đăng xuất
                if (gioHang.Any(i => i.LoaiItem == "VE"))
                {
                    bool removedAny = false;
                    foreach (var veItem in gioHang.Where(i => i.LoaiItem == "VE").ToList())
                    {
                        string lcCheck = (veItem.MaLichChieu ?? "").Trim();
                        string gheCheck = (veItem.MaGhe ?? "").Trim();
                        bool daBan = db.VEs.Any(v => v.MA_LICHCHIEU.Trim() == lcCheck && v.MA_GHE.Trim() == gheCheck && v.TRANGTHAI != "Đã hủy");
                        if (daBan)
                        {
                            gioHang.Remove(veItem);
                            removedAny = true;
                        }
                    }
                    if (removedAny) PersistCart(gioHang);
                }

                Session["GioHang"] = gioHang;
            }
            return gioHang;
        }

        /// <summary>
        /// Badge hiển thị số lượng item giỏ hàng trên thanh điều hướng Header.
        /// </summary>
        [ChildActionOnly]
        public ActionResult GioHangBadge()
        {
            var gioHang = GetGioHang();
            int totalCount = gioHang.Sum(i => i.SoLuong);
            return PartialView("_GioHangPartial", totalCount);
        }

        #endregion

        #region XEM & QUẢN LÝ GIỎ HÀNG (Barem 1.5 điểm)

        // GET: /GioHang/Index
        public ActionResult Index(string maKM = null)
        {
            var gioHang = GetGioHang();
            var model = new GioHangViewModel
            {
                Items = gioHang
            };

            // 1. Tự động lấy thông tin khách hàng nếu đã đăng nhập
            var sessionKh = Session["KhachHang"] as KHACHHANG;
            if (sessionKh != null && !string.IsNullOrEmpty(sessionKh.MA_KHACHHANG))
            {
                string maKhSession = sessionKh.MA_KHACHHANG.Trim();
                var kh = db.KHACHHANGs.Include(k => k.TAIKHOAN).FirstOrDefault(k => k.MA_KHACHHANG.Trim() == maKhSession) ?? sessionKh;
                model.HoTen = kh.TAIKHOAN != null ? kh.TAIKHOAN.HOTEN : null;
                model.Email = kh.TAIKHOAN != null ? kh.TAIKHOAN.EMAIL : null;
                model.SoDienThoai = kh.TAIKHOAN != null ? kh.TAIKHOAN.SDT : null;
                model.HangThanhVien = !string.IsNullOrEmpty(kh.HANGTHANHVIEN) ? kh.HANGTHANHVIEN.Trim().ToUpper() : "MEMBER";

                // Chiết khấu thành viên theo barem Loyalty: VIP 5%, VVIP 10%
                if (model.HangThanhVien == "VVIP")
                {
                    model.PhanTramChietKhau = 10;
                }
                else if (model.HangThanhVien == "VIP")
                {
                    model.PhanTramChietKhau = 5;
                }
                else
                {
                    model.PhanTramChietKhau = 0;
                }

                if (model.PhanTramChietKhau > 0 && model.TongTienHang > 0)
                {
                    model.ChietKhauThanhVien = Math.Round(model.TongTienHang * (model.PhanTramChietKhau / 100m));
                }
            }

            // 2. Xử lý mã khuyến mãi nếu có
            string promoCode = maKM ?? Session["MaKhuyenMaiGioHang"] as string;
            if (!string.IsNullOrWhiteSpace(promoCode))
            {
                promoCode = promoCode.Trim().ToUpper();
                var km = db.KHUYENMAIs.FirstOrDefault(k => (k.MA_KM.Trim().ToUpper() == promoCode || (k.MA_CODE != null && k.MA_CODE.Trim().ToUpper() == promoCode)) && k.TRANGTHAI == "HoatDong");
                if (km != null && DateTime.Now >= km.NGAYBATDAU && DateTime.Now <= km.NGAYKETTHUC)
                {
                    model.MaKhuyenMai = km.MA_KM.Trim();
                    decimal discount = 0m;
                    if (km.GIAMGIA_PHANTRAM > 0)
                    {
                        discount = model.TongTienHang * (km.GIAMGIA_PHANTRAM / 100m);
                        if (km.GIAMGIA_TOIDA.HasValue && discount > km.GIAMGIA_TOIDA.Value)
                        {
                            discount = km.GIAMGIA_TOIDA.Value;
                        }
                    }

                    if (discount > model.TongTienHang) discount = model.TongTienHang;
                    model.GiamGiaKhuyenMai = discount;
                    Session["MaKhuyenMaiGioHang"] = model.MaKhuyenMai;
                    ViewBag.KMTen = km.TEN_KM;
                }
                else
                {
                    ViewBag.KMLoi = "Mã khuyến mãi không hợp lệ hoặc đã hết hạn.";
                    Session.Remove("MaKhuyenMaiGioHang");
                }
            }

            return View(model);
        }

        #endregion

        #region THÊM SẢN PHẨM VÀO GIỎ HÀNG (Mua 1 & Mua N có tùy chọn)

        /// <summary>
        /// Mua 1 sản phẩm nhanh hoặc mua N sản phẩm Bắp Nước kèm tùy chọn Size và Số lượng.
        /// </summary>
        [HttpPost]
        public ActionResult ThemBapNuocVaoGio(string maSanPham, string tuyChon = "Tiêu chuẩn (Size Vừa)", int soLuong = 1, string returnUrl = null)
        {
            bool isAjax = Request.IsAjaxRequest() || Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            if (string.IsNullOrWhiteSpace(maSanPham))
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Sản phẩm không hợp lệ." });
                }
                TempData["ToastMessage"] = "Sản phẩm không hợp lệ.";
                TempData["ToastType"] = "danger";
                return RedirectToAction("CuaHangBapNuoc");
            }

            if (soLuong <= 0) soLuong = 1;

            string id = maSanPham.Trim();
            var sp = db.BAPNUOCs.FirstOrDefault(b => b.MA_SANPHAM.Trim() == id);
            if (sp == null)
            {
                if (isAjax)
                {
                    return Json(new { success = false, message = "Không tìm thấy món ăn/nước uống." });
                }
                TempData["ToastMessage"] = "Không tìm thấy món ăn/nước uống.";
                TempData["ToastType"] = "danger";
                return RedirectToAction("CuaHangBapNuoc");
            }

            var gioHang = GetGioHang();

            // Tính đơn giá theo tùy chọn Size
            decimal donGia = sp.GIABAN;
            if (!string.IsNullOrEmpty(tuyChon))
            {
                if (tuyChon.Contains("Size Lớn") || tuyChon.Contains("Size L"))
                {
                    donGia += 10000m;
                }
                else if (tuyChon.Contains("Size Khổng lồ") || tuyChon.Contains("Size XL"))
                {
                    donGia += 20000m;
                }
                else if (tuyChon.Contains("Size Nhỏ") || tuyChon.Contains("Size S"))
                {
                    donGia = Math.Max(0m, donGia - 10000m);
                }
            }

            // Key duy nhất cho sản phẩm kèm tùy chọn size
            string safeTuyChon = string.IsNullOrWhiteSpace(tuyChon) ? "Size Vừa" : tuyChon.Trim();
            string itemKey = $"FNB_{id}_{safeTuyChon.Replace(" ", "")}";

            var tonTai = gioHang.FirstOrDefault(i => i.MaItem == itemKey);
            if (tonTai != null)
            {
                tonTai.SoLuong += soLuong;
            }
            else
            {
                gioHang.Add(new GioHangItem
                {
                    LoaiItem = "BAPNUOC",
                    MaItem = itemKey,
                    MaBapNuoc = sp.MA_SANPHAM.Trim(),
                    TenSanPham = sp.TEN_SANPHAM,
                    HinhAnh = sp.HINHANH,
                    TuyChon = safeTuyChon,
                    DonGia = donGia,
                    SoLuong = soLuong
                });
            }

            PersistCart(gioHang);
            string msg = $"Đã thêm {soLuong}x {sp.TEN_SANPHAM} ({safeTuyChon}) vào giỏ hàng!";
            TempData["ToastMessage"] = msg;
            TempData["ToastType"] = "success";

            if (isAjax)
            {
                int totalCount = gioHang.Sum(i => i.SoLuong);
                return Json(new
                {
                    success = true,
                    message = msg,
                    totalItems = totalCount,
                    cartUrl = Url.Action("Index", "GioHang")
                });
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("CuaHangBapNuoc");
        }

        /// <summary>
        /// Thêm danh sách Ghế xem phim đã chọn tại trang ChonGhe vào Giỏ hàng
        /// </summary>
        [HttpPost]
        public ActionResult ThemGheVaoGio(string maLichChieu, string danhSachGhe, string returnUrl = null)
        {
            if (string.IsNullOrWhiteSpace(maLichChieu) || string.IsNullOrWhiteSpace(danhSachGhe))
            {
                TempData["ToastMessage"] = "Vui lòng chọn ít nhất 1 ghế để thêm vào giỏ hàng.";
                TempData["ToastType"] = "warning";
                return RedirectToAction("DanhSachPhim", "Movies");
            }

            string lcId = maLichChieu.Trim();
            var lc = db.LICHCHIEUx
                .Include(l => l.PHIM)
                .Include(l => l.PHONGCHIEU.RAPCHIEU)
                .Include(l => l.KHUNGGIO)
                .FirstOrDefault(l => l.MA_LICHCHIEU.Trim() == lcId);

            if (lc == null)
            {
                TempData["ToastMessage"] = "Suất chiếu không tồn tại.";
                TempData["ToastType"] = "danger";
                return RedirectToAction("DanhSachPhim", "Movies");
            }

            var listGhe = danhSachGhe.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                     .Select(g => g.Trim().ToUpper())
                                     .Distinct()
                                     .ToList();

            var gioHang = GetGioHang();
            int existingTicketsInCart = gioHang.Count(i => i.LoaiItem == "VE");
            var newSeatIds = listGhe.Where(maGhe => !gioHang.Any(i => i.MaItem == $"VE_{lcId}_{maGhe}")).ToList();

            if (existingTicketsInCart + newSeatIds.Count > SeatHoldService.MAX_SEATS_PER_BOOKING)
            {
                TempData["ToastMessage"] = $"Giỏ hàng chỉ được giữ tối đa {SeatHoldService.MAX_SEATS_PER_BOOKING} ghế cho 1 đơn hàng.";
                TempData["ToastType"] = "warning";
                return RedirectToAction("ChonGhe", "Booking", new { maLichChieu = lcId });
            }

            // Kiểm tra ghế đã bán trong CSDL
            var bookedSeats = db.VEs
                .Where(v => v.MA_LICHCHIEU.Trim() == lcId && v.TRANGTHAI != "Đã hủy")
                .Select(v => v.MA_GHE)
                .ToList()
                .Where(x => !string.IsNullOrEmpty(x))
                .Select(x => x.Trim().ToUpper())
                .ToList();

            var soldConflicts = listGhe.Where(g => bookedSeats.Contains(g)).ToList();
            if (soldConflicts.Any())
            {
                TempData["ToastMessage"] = "Một số ghế bạn chọn vừa được người khác đặt mua. Vui lòng chọn lại.";
                TempData["ToastType"] = "danger";
                return RedirectToAction("ChonGhe", "Booking", new { maLichChieu = lcId });
            }

            // Kiểm tra quy tắc rạp (tối đa 8 ghế, ghế đôi, ghế liền kề, chống ghế mồ côi)
            var seatsInRoom = db.GHEs.Include(g => g.LOAIGHE).Where(g => g.MA_PHONG.Trim() == lc.MA_PHONG.Trim()).ToList();
            if (!SeatHoldService.ValidateSeatRules(seatsInRoom, listGhe, bookedSeats, out string seatRuleError))
            {
                TempData["ToastMessage"] = seatRuleError;
                TempData["ToastType"] = "warning";
                return RedirectToAction("ChonGhe", "Booking", new { maLichChieu = lcId });
            }

            int countAdded = 0;

            string lcRoomId = lc.MA_PHONG != null ? lc.MA_PHONG.Trim() : "";
            foreach (var maGhe in listGhe)
            {
                var ghe = db.GHEs.Include(g => g.LOAIGHE).FirstOrDefault(g => g.MA_GHE.Trim() == maGhe && g.MA_PHONG.Trim() == lcRoomId);
                if (ghe == null) continue;

                string itemKey = $"VE_{lcId}_{maGhe}";
                if (!gioHang.Any(i => i.MaItem == itemKey))
                {
                    decimal giaVe = (ghe.LOAIGHE != null ? ghe.LOAIGHE.GIATVE : 0m) + (lc.GIATVE_PHUTROI ?? 0m);
                    string tenPhim = lc.PHIM != null ? lc.PHIM.TEN_PHIM : "Phim chiếu rạp";
                    string tenPhong = lc.PHONGCHIEU != null ? lc.PHONGCHIEU.TEN_PHONG : "";
                    string tenRap = (lc.PHONGCHIEU != null && lc.PHONGCHIEU.RAPCHIEU != null) ? lc.PHONGCHIEU.RAPCHIEU.TEN_RAP : "";
                    string tenLoaiGhe = (ghe.LOAIGHE != null && !string.IsNullOrEmpty(ghe.LOAIGHE.TEN_LOAIGHE)) ? ghe.LOAIGHE.TEN_LOAIGHE : "Ghế thường";
                    TimeSpan gioBatDau = lc.KHUNGGIO != null ? lc.KHUNGGIO.GIOBATDAU : TimeSpan.Zero;

                    gioHang.Add(new GioHangItem
                    {
                        LoaiItem = "VE",
                        MaItem = itemKey,
                        MaLichChieu = lcId,
                        MaPhim = lc.MA_PHIM != null ? lc.MA_PHIM.Trim() : "",
                        TenPhim = tenPhim,
                        TenPhong = tenPhong,
                        TenRap = tenRap,
                        MaGhe = ghe.MA_GHE.Trim(),
                        TenGhe = !string.IsNullOrEmpty(ghe.SOGHE) ? ghe.SOGHE.Trim() : ghe.MA_GHE.Trim(),
                        LoaiGhe = tenLoaiGhe,
                        NgayChieu = lc.NGAYCHIEU,
                        GioChieu = gioBatDau,
                        TenSanPham = $"Vé xem phim: {tenPhim}",
                        HinhAnh = lc.PHIM != null ? lc.PHIM.POSTER : null,
                        TuyChon = $"Ghế {ghe.SOGHE} ({tenLoaiGhe}) - {tenPhong} ({lc.NGAYCHIEU:dd/MM/yyyy} {gioBatDau:hh\\:mm})",
                        DonGia = giaVe,
                        SoLuong = 1
                    });
                    countAdded++;
                }
            }

            PersistCart(gioHang);
            TempData["ToastMessage"] = $"Đã thêm thành công {countAdded} vé ghế vào giỏ hàng!";
            TempData["ToastType"] = "success";

            return RedirectToAction("Index");
        }

        #endregion

        #region HIỆU CHỈNH SỐ LƯỢNG & XÓA KHỎI GIỎ HÀNG (Barem đầy đủ)

        /// <summary>
        /// Cập nhật số lượng của một dòng sản phẩm trong giỏ hàng.
        /// </summary>
        [HttpPost]
        public ActionResult CapNhatSoLuong(string maItem, int soLuong)
        {
            var gioHang = GetGioHang();
            var item = gioHang.FirstOrDefault(i => i.MaItem == maItem);
            if (item != null)
            {
                if (item.LoaiItem == "VE")
                {
                    item.SoLuong = 1;
                }
                else
                {
                    if (soLuong <= 0)
                    {
                        gioHang.Remove(item);
                        TempData["ToastMessage"] = $"Đã xóa {item.TenSanPham} khỏi giỏ hàng.";
                    }
                    else
                    {
                        item.SoLuong = soLuong;
                        TempData["ToastMessage"] = $"Đã cập nhật số lượng cho {item.TenSanPham}: {soLuong}.";
                    }
                }
                PersistCart(gioHang);
                TempData["ToastType"] = "success";
            }
            return RedirectToAction("Index");
        }

        /// <summary>
        /// Xóa 1 dòng sản phẩm khỏi giỏ hàng.
        /// </summary>
        [HttpPost]
        public ActionResult XoaItem(string maItem)
        {
            var gioHang = GetGioHang();
            var item = gioHang.FirstOrDefault(i => i.MaItem == maItem);
            if (item != null)
            {
                gioHang.Remove(item);
                PersistCart(gioHang);
                TempData["ToastMessage"] = $"Đã xóa {item.TenSanPham} khỏi giỏ hàng.";
                TempData["ToastType"] = "info";
            }
            return RedirectToAction("Index");
        }

        /// <summary>
        /// Xóa toàn bộ sản phẩm khỏi giỏ hàng.
        /// </summary>
        [HttpPost]
        public ActionResult XoaGioHang()
        {
            Session.Remove("GioHang");
            Session.Remove("MaKhuyenMaiGioHang");
            PersistCart(new List<GioHangItem>());
            TempData["ToastMessage"] = "Đã xóa toàn bộ giỏ hàng.";
            TempData["ToastType"] = "info";
            return RedirectToAction("Index");
        }

        /// <summary>
        /// Áp dụng mã khuyến mãi vào giỏ hàng.
        /// </summary>
        [HttpPost]
        public ActionResult ApDungKhuyenMai(string maKM)
        {
            if (string.IsNullOrWhiteSpace(maKM))
            {
                Session.Remove("MaKhuyenMaiGioHang");
                TempData["ToastMessage"] = "Đã hủy áp dụng mã khuyến mãi.";
                TempData["ToastType"] = "info";
                return RedirectToAction("Index");
            }

            string promo = maKM.Trim().ToUpper();
            var km = db.KHUYENMAIs.FirstOrDefault(k => (k.MA_KM.Trim().ToUpper() == promo || (k.MA_CODE != null && k.MA_CODE.Trim().ToUpper() == promo)) && k.TRANGTHAI == "HoatDong");
            if (km != null && DateTime.Now >= km.NGAYBATDAU && DateTime.Now <= km.NGAYKETTHUC)
            {
                Session["MaKhuyenMaiGioHang"] = km.MA_KM.Trim();
                TempData["ToastMessage"] = $"Áp dụng thành công mã {km.MA_KM}: {km.TEN_KM}!";
                TempData["ToastType"] = "success";
            }
            else
            {
                TempData["ToastMessage"] = "Mã khuyến mãi không tồn tại hoặc đã hết hiệu lực.";
                TempData["ToastType"] = "danger";
            }
            return RedirectToAction("Index");
        }

        #endregion

        #region XÁC NHẬN ĐẶT HÀNG & LƯU CSDL EF6 (DONHANG, VE, CHITIET_BAPNUOC)

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult XacNhanDatHang(GioHangViewModel form)
        {
            if (form == null) form = new GioHangViewModel();

            var gioHang = GetGioHang();
            if (gioHang == null || !gioHang.Any())
            {
                TempData["ToastMessage"] = "Giỏ hàng của bạn đang trống. Vui lòng chọn vé hoặc bắp nước trước khi thanh toán.";
                TempData["ToastType"] = "warning";
                return RedirectToAction("Index");
            }

            // 1. Xác định khách hàng đặt (nếu là khách vãng lai, tự động dùng/tạo hồ sơ KH vãng lai TK000 để thỏa CK_DONHANG_NGUOITAO)
            string maKh = null;
            var sessionKh = Session["KhachHang"] as KHACHHANG;
            if (sessionKh != null && !string.IsNullOrEmpty(sessionKh.MA_KHACHHANG))
            {
                maKh = sessionKh.MA_KHACHHANG.Trim();
            }
            else
            {
                const string guestId = "TK000";
                bool hasGuestKh = db.KHACHHANGs.Any(k => k.MA_KHACHHANG.Trim() == guestId);
                if (!hasGuestKh)
                {
                    bool hasGuestTk = db.TAIKHOANs.Any(t => t.MA_TAIKHOAN.Trim() == guestId);
                    if (!hasGuestTk)
                    {
                        db.TAIKHOANs.Add(new TAIKHOAN
                        {
                            MA_TAIKHOAN = guestId,
                            HOTEN = "Khách vãng lai",
                            SDT = "0000000000",
                            EMAIL = "guest@cineverse.vn",
                            MATKHAU = Helpers.PasswordHelper.HashPassword(Guid.NewGuid().ToString("N")),
                            NGAYTAO = DateTime.Now,
                            TRANGTHAI = "HoatDong"
                        });
                    }

                    db.KHACHHANGs.Add(new KHACHHANG
                    {
                        MA_KHACHHANG = guestId,
                        CCCD = null,
                        DIEMTICHLUY = 0,
                        HANGTHANHVIEN = "Member"
                    });
                    db.SaveChanges();
                }
                maKh = guestId;
            }

            // 2. Lấy mã lịch chiếu (từ vé đầu tiên nếu có, hoặc lịch chiếu mới nhất đang mở)
            var firstVe = gioHang.FirstOrDefault(i => i.LoaiItem == "VE");
            string maLichChieu = firstVe != null ? firstVe.MaLichChieu : db.LICHCHIEUx.Select(l => l.MA_LICHCHIEU).FirstOrDefault();

            // 3. Tính toán các khoản tiền
            decimal tienVe = gioHang.Where(i => i.LoaiItem == "VE").Sum(i => i.ThanhTien);
            decimal tienMonAn = gioHang.Where(i => i.LoaiItem == "BAPNUOC").Sum(i => i.ThanhTien);
            decimal tongTienHang = tienVe + tienMonAn;

            // Chiết khấu thành viên
            decimal chietKhau = 0m;
            if (sessionKh != null)
            {
                string rank = !string.IsNullOrEmpty(sessionKh.HANGTHANHVIEN) ? sessionKh.HANGTHANHVIEN.Trim().ToUpper() : "MEMBER";
                if (rank == "VVIP") chietKhau = Math.Round(tongTienHang * 0.10m);
                else if (rank == "VIP") chietKhau = Math.Round(tongTienHang * 0.05m);
            }

            // Giảm giá khuyến mãi
            decimal giamGiaKM = 0m;
            string promoCode = Session["MaKhuyenMaiGioHang"] as string;
            string maKmDb = null;
            if (!string.IsNullOrWhiteSpace(promoCode))
            {
                var km = db.KHUYENMAIs.FirstOrDefault(k => (k.MA_KM.Trim().ToUpper() == promoCode.ToUpper() || (k.MA_CODE != null && k.MA_CODE.Trim().ToUpper() == promoCode.ToUpper())) && k.TRANGTHAI == "HoatDong");
                if (km != null && km.GIAMGIA_PHANTRAM > 0)
                {
                    maKmDb = km.MA_KM.Trim();
                    giamGiaKM = tongTienHang * (km.GIAMGIA_PHANTRAM / 100m);
                    if (km.GIAMGIA_TOIDA.HasValue && giamGiaKM > km.GIAMGIA_TOIDA.Value)
                    {
                        giamGiaKM = km.GIAMGIA_TOIDA.Value;
                    }
                }
            }

            decimal tongGiam = chietKhau + giamGiaKM;
            decimal tongThanhToan = Math.Max(0m, tongTienHang - tongGiam);

            // 4. Tạo DONHANG
            int soDonHang = 1;

            var danhSachMaDH = db.DONHANGs.Select(d => d.MA_DONHANG).ToList();

            foreach (var ma in danhSachMaDH)
            {
                if (!string.IsNullOrWhiteSpace(ma) && ma.Trim().StartsWith("DH"))
                {
                    int so;

                    if (int.TryParse(ma.Trim().Substring(2), out so) && so >= soDonHang)
                    {
                        soDonHang = so + 1;
                    }
                }
            }

            if (soDonHang > 999)
            {
                TempData["ToastMessage"] = "Đã hết mã đơn hàng có thể sử dụng.";
                TempData["ToastType"] = "danger";
                return RedirectToAction("Index");
            }

            string maDonHang = "DH" + soDonHang.ToString("D3");
            string maCheckIn = "CV-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();

            string phuongThuc = string.IsNullOrWhiteSpace(form.PhuongThucThanhToan) ? "VietQR" : form.PhuongThucThanhToan.Trim();
            bool isOnlinePayment = phuongThuc.Equals("VietQR", StringComparison.OrdinalIgnoreCase)
                || phuongThuc.Equals("VNPay", StringComparison.OrdinalIgnoreCase);

            var donHang = new DONHANG
            {
                MA_DONHANG = maDonHang,
                MA_KHACHHANG = maKh,
                MA_LICHCHIEU = maLichChieu,
                MA_KM = maKmDb,
                NGAYDAT = DateTime.Now,
                TIENVE = tienVe,
                TIENMONAN = tienMonAn,
                TIENGIAM = tongGiam,
                TONGTIEN = tongThanhToan,
                TRANGTHAI = "ChoThanhToan",
                PHUONGTHUCTHANHTOAN = phuongThuc,
                TRANGTHAITHANHTOAN = "ChuaThanhToan",
                MACHECKIN = maCheckIn,
                TRANGTHAISOATVE = "ChuaSoatVe",
                TRANGTHAINHANBAPNUOC = tienMonAn > 0 ? "ChuaNhan" : "KhongCo"
            };

            db.DONHANGs.Add(donHang);

            // Kiểm tra lần cuối xem có ghế nào trong giỏ đã bị đặt trước khi tạo đơn
            var ticketItemsInCart = gioHang.Where(i => i.LoaiItem == "VE").ToList();
            if (ticketItemsInCart.Count > SeatHoldService.MAX_SEATS_PER_BOOKING)
            {
                TempData["ToastMessage"] = $"Mỗi đơn hàng chỉ được đặt tối đa {SeatHoldService.MAX_SEATS_PER_BOOKING} ghế.";
                TempData["ToastType"] = "warning";
                return RedirectToAction("Index");
            }

            foreach (var veItem in ticketItemsInCart)
            {
                string lcCheck = (veItem.MaLichChieu ?? "").Trim();
                string gheCheck = (veItem.MaGhe ?? "").Trim();
                bool daBan = db.VEs.Any(v => v.MA_LICHCHIEU.Trim() == lcCheck && v.MA_GHE.Trim() == gheCheck && v.TRANGTHAI != "Đã hủy");
                if (daBan)
                {
                    TempData["ToastMessage"] = $"Ghế {veItem.TenGhe} đã có người đặt mua trước đó. Vui lòng xóa ghế này khỏi giỏ hàng và chọn ghế khác.";
                    TempData["ToastType"] = "danger";
                    return RedirectToAction("Index");
                }

                // Xóa vé đã hủy trước đó của cùng suất/ghế để không vi phạm UQ_GHE_LICH
                var staleCancelled = db.VEs.Where(v => v.MA_LICHCHIEU.Trim() == lcCheck && v.MA_GHE.Trim() == gheCheck && v.TRANGTHAI == "Đã hủy").ToList();
                if (staleCancelled.Any())
                {
                    db.VEs.RemoveRange(staleCancelled);
                }
            }

            // 5. Lưu VEs nếu có
            int soVe = 1;

            var danhSachMaVe = db.VEs.Select(v => v.MA_VE).ToList();
            foreach (var ma in from ma in danhSachMaVe
                               where !string.IsNullOrWhiteSpace(ma) && ma.Trim().StartsWith("VE")
                               select ma)
            {
                int so;
                if (int.TryParse(ma.Trim().Substring(2), out so) && so >= soVe)
                {
                    soVe = so + 1;
                }
            }

            foreach (var item in gioHang.Where(i => i.LoaiItem == "VE"))
            {
                string maVe = "VE" + soVe.ToString("D3");
                soVe++;

                var ve = new VE
                {
                    MA_VE = maVe,
                    MA_DONHANG = maDonHang,
                    MA_LICHCHIEU = item.MaLichChieu,
                    MA_GHE = item.MaGhe,
                    DONGIA = item.DonGia,
                    TRANGTHAI = "Đã đặt"
                };

                db.VEs.Add(ve);
            }

            // 6. Lưu CHITIET_BAPNUOC nếu có
            int soChiTiet = 1;

            var danhSachMaCT = db.CHITIET_BAPNUOC
                                 .Select(c => c.MA_CHITIET)
                                 .ToList();

            foreach (var ma in danhSachMaCT)
            {
                if (!string.IsNullOrWhiteSpace(ma) && ma.Trim().StartsWith("CTB"))
                {
                    int so;

                    if (int.TryParse(ma.Trim().Substring(3), out so) && so >= soChiTiet)
                    {
                        soChiTiet = so + 1;
                    }
                }
            }

            foreach (var item in gioHang.Where(i => i.LoaiItem == "BAPNUOC"))
            {
                string maCt = "CTB" + soChiTiet.ToString("D7");
                soChiTiet++;

                var ct = new CHITIET_BAPNUOC
                {
                    MA_CHITIET = maCt,
                    MA_DONHANG = maDonHang,
                    MA_SANPHAM = item.MaBapNuoc,
                    SOLUONG = item.SoLuong,
                    DONGIA = item.DonGia,
                    THANHTIEN = item.ThanhTien
                };

                db.CHITIET_BAPNUOC.Add(ct);

                // Cập nhật tồn kho bắp nước
                string spCode = (item.MaBapNuoc ?? "").Trim();
                var spDb = db.BAPNUOCs.FirstOrDefault(b => b.MA_SANPHAM.Trim() == spCode);
                if (spDb != null)
                {
                    spDb.SOLUONGTON = Math.Max(0, spDb.SOLUONGTON - item.SoLuong);
                }
            }

            // Cập nhật lượt sử dụng khuyến mãi nếu có
            if (!string.IsNullOrWhiteSpace(maKmDb))
            {
                var kmUsed = db.KHUYENMAIs.FirstOrDefault(k => k.MA_KM.Trim() == maKmDb);
                if (kmUsed != null)
                {
                    kmUsed.SO_LUOT_DADUNG += 1;
                }
            }


            // Lưu đơn hàng, vé và bắp nước
            try
            {
                db.SaveChanges();
            }
            catch (System.Data.Entity.Validation.DbEntityValidationException ex)
            {
                string chiTietLoi = "";

                foreach (var entityError in ex.EntityValidationErrors)
                {
                    chiTietLoi += "Bảng: "
                        + entityError.Entry.Entity.GetType().Name + "\n";

                    foreach (var validationError in entityError.ValidationErrors)
                    {
                        chiTietLoi += "Thuộc tính: "
                            + validationError.PropertyName
                            + " - Lỗi: "
                            + validationError.ErrorMessage + "\n";
                    }
                }

                throw new Exception(chiTietLoi, ex);
            }
            // 7. Dọn dẹp giỏ hàng (cả Session lẫn lưu trữ bền vững)
            Session.Remove("GioHang");
            Session.Remove("MaKhuyenMaiGioHang");
            PersistCart(new List<GioHangItem>());

            // 8. Điều hướng sang đúng cổng thanh toán nếu chọn online (VietQR / VNPay)
            if (isOnlinePayment)
            {
                if (phuongThuc.Equals("VNPay", StringComparison.OrdinalIgnoreCase))
                {
                    return RedirectToAction("ThanhToanVNPay", "Payment", new { maDonHang = maDonHang });
                }
                return RedirectToAction("ThanhToanVietQR", "Payment", new { maDonHang = maDonHang });
            }

            TempData["ToastMessage"] = "Đặt hàng thành công! Mã đơn của bạn là: " + maDonHang;
            TempData["ToastType"] = "success";

            return RedirectToAction("DatHangThanhCong", new { id = maDonHang });
        }

        // GET: /GioHang/DatHangThanhCong/{id}
        public ActionResult DatHangThanhCong(string id)
        {
            if (string.IsNullOrEmpty(id)) return RedirectToAction("TrangChu", "Home");

            string maDh = id.Trim();
            var donHang = db.DONHANGs
                .Include(d => d.KHACHHANG)
                .Include(d => d.KHACHHANG.TAIKHOAN)
                .Include(d => d.LICHCHIEU.PHIM)
                .Include(d => d.LICHCHIEU.PHONGCHIEU.RAPCHIEU)
                .Include(d => d.LICHCHIEU.KHUNGGIO)
                .Include(d => d.VEs.Select(v => v.GHE.LOAIGHE))
                .Include(d => d.CHITIET_BAPNUOC.Select(c => c.BAPNUOC))
                .FirstOrDefault(d => d.MA_DONHANG.Trim() == maDh);

            if (donHang == null) return HttpNotFound();

            return View(donHang);
        }

        #endregion

        #region CỬA HÀNG BẮP NƯỚC ĐỘC LẬP (F&B Catalog)

        // GET: /GioHang/CuaHangBapNuoc
        public ActionResult CuaHangBapNuoc(string phanLoai = null, string search = null)
        {
            var query = db.BAPNUOCs.Where(b => b.TRANGTHAI == "DangBan").AsQueryable();

            if (!string.IsNullOrWhiteSpace(phanLoai) && phanLoai != "TatCa")
            {
                query = query.Where(b => b.PHANLOAI == phanLoai);
                ViewBag.PhanLoai = phanLoai;
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string kw = search.Trim();
                query = query.Where(b => b.TEN_SANPHAM.Contains(kw) || (b.MOTA != null && b.MOTA.Contains(kw)));
                ViewBag.Search = kw;
            }

            var list = query.OrderBy(b => b.PHANLOAI).ThenBy(b => b.GIABAN).ToList();
            ViewBag.PhanLoaiList = db.BAPNUOCs.Where(b => b.TRANGTHAI == "DangBan").Select(b => b.PHANLOAI).Distinct().ToList();

            return View(list);
        }

        #endregion
    }
}
