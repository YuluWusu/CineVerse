using DoAn_QuanLyVeXemPhimTrucTiep.Models;
using System.Linq;
using System.Web.Http;
using System.Data.Entity;
namespace DoAn_QuanLyVeXemPhimTrucTiep.Controllers.Api
{
    public class PhimAPIController : ApiController
    {
        private readonly QL_VEPHIMEntities db = new QL_VEPHIMEntities();


        //Thêm
        [HttpPost]
        public int InsertNewPhim(PHIM phimMoi,
                           string[] selectedTheLoais = null)
        {
            if (phimMoi == null ||
                string.IsNullOrWhiteSpace(phimMoi.MA_PHIM) ||
                string.IsNullOrWhiteSpace(phimMoi.TEN_PHIM))
            {
                return 0;
            }

            bool daTonTai = db.PHIMs.Any(
                p => p.MA_PHIM == phimMoi.MA_PHIM);

            if (daTonTai)
            {
                return 0;
            }

            if (string.IsNullOrWhiteSpace(phimMoi.TRANGTHAI))
            {
                phimMoi.TRANGTHAI = "Đang chiếu";
            }

            db.PHIMs.Add(phimMoi);

            if (selectedTheLoais != null)
            {
                foreach (var maTl in selectedTheLoais)
                {
                    string cleanTl = (maTl ?? "").Trim();

                    var tl = db.THELOAIs.FirstOrDefault(
                        t => t.MA_THELOAI.Trim() == cleanTl);

                    if (tl != null)
                    {
                        phimMoi.THELOAIs.Add(tl);
                    }
                }
            }

            db.SaveChanges();

            return 1;
        }

        // Sửa

        [HttpPut]
        public int UpdatePhim(PHIM phimMoi, string[] selectedTheLoais = null)
        {
            if (phimMoi == null ||
                string.IsNullOrWhiteSpace(phimMoi.MA_PHIM))
            {
                return 0;
            }

            string maPhim = phimMoi.MA_PHIM.Trim();

            var phim = db.PHIMs
                .Include(p => p.THELOAIs)
                .FirstOrDefault(p => p.MA_PHIM.Trim() == maPhim);

            if (phim == null)
            {
                return 0;
            }

            phim.TEN_PHIM = phimMoi.TEN_PHIM;
            phim.THOILUONG = phimMoi.THOILUONG;
            phim.NGAYKHOICHIEU = phimMoi.NGAYKHOICHIEU;
            phim.MOTA = phimMoi.MOTA;
            phim.DAO_DIEN = phimMoi.DAO_DIEN;
            phim.DIEN_VIEN = phimMoi.DIEN_VIEN;
            phim.GIOI_HAN_TUOI = phimMoi.GIOI_HAN_TUOI;
            phim.TRANGTHAI = phimMoi.TRANGTHAI;

          
            if (!string.IsNullOrWhiteSpace(phimMoi.POSTER))
            {
                phim.POSTER = phimMoi.POSTER;
            }

  
            phim.THELOAIs.Clear();

            if (selectedTheLoais != null)
            {
                foreach (var maTl in selectedTheLoais)
                {
                    string cleanTl = (maTl ?? "").Trim();

                    var tl = db.THELOAIs.FirstOrDefault(
                        t => t.MA_THELOAI.Trim() == cleanTl);

                    if (tl != null)
                    {
                        phim.THELOAIs.Add(tl);
                    }
                }
            }

            db.SaveChanges();

            return 1;
        }

        // Xóa

        [HttpDelete]
        public int DeletePhim(string maPhim)
        {
            var phim = db.PHIMs
                .FirstOrDefault(p => p.MA_PHIM == maPhim);

            if (phim == null)
            {
                return 0;
            }

            phim.TRANGTHAI = "Ngừng chiếu";
            db.SaveChanges();

            return 1;
        }
    }
}