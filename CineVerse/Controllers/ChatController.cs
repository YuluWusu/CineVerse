using DoAn_QuanLyVeXemPhimTrucTiep.Models;
using DoAn_QuanLyVeXemPhimTrucTiep.Services;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Controllers
{
    public class ChatController : Controller
    {
        private readonly QL_VEPHIMEntities data = new QL_VEPHIMEntities();
        private readonly GeminiService geminiService = new GeminiService();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Ask(ChatRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
            {
                return Json(new { success = false, message = "Vui lòng nhập câu hỏi." });
            }

            string question = request.Message.Trim();

            if (question.Length > 1000)
            {
                return Json(new { success = false, message = "Câu hỏi không được dài quá 1000 ký tự." });
            }

            try
            {
                var movies = data.PHIMs
                    .OrderByDescending(p => p.NGAYKHOICHIEU)
                    .Take(50)
                    .Select(p => new
                    {
                        p.MA_PHIM,
                        p.TEN_PHIM,
                        p.THOILUONG,
                        p.NGAYKHOICHIEU,
                        p.MOTA,
                        p.DAO_DIEN,
                        p.DIEN_VIEN,
                        p.GIOI_HAN_TUOI,
                        p.TRANGTHAI
                    })
                    .ToList();

                var schedules = data.LICHCHIEUx
                    .OrderByDescending(l => l.NGAYCHIEU)
                    .Take(100)
                    .Select(l => new
                    {
                        MovieName = l.PHIM.TEN_PHIM,
                        Date = l.NGAYCHIEU,
                        StartTime = l.KHUNGGIO.GIOBATDAU,
                        RoomName = l.PHONGCHIEU.TEN_PHONG
                    })
                    .ToList();

                string context = GeminiService.BuildCinemaContext(movies, schedules);
                string answer = await geminiService.AskAsync(question, context);

                return Json(new { success = true, message = answer });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    message = "Chatbot lỗi: " + ex.Message
                });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                data.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    public class ChatRequest
    {
        public string Message { get; set; }
    }
}
