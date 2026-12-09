using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class MovieService
    {
        private QL_VEPHIMEntities db;

        public MovieService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public MovieService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        public List<PHIM> GetAllMovies()
        {
            return db.PHIMs.OrderByDescending(p => p.MA_PHIM).ToList();
        }

        public PHIM GetMovieById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.PHIMs.FirstOrDefault(p => p.MA_PHIM.Trim() == trimmed);
        }

        public void AddMovie(PHIM phim)
        {
            db.PHIMs.Add(phim);
            db.SaveChanges();
        }

        public void UpdateMovie(PHIM phim)
        {
            if (phim == null || string.IsNullOrWhiteSpace(phim.MA_PHIM)) return;
            string trimmed = phim.MA_PHIM.Trim();
            var p = db.PHIMs.FirstOrDefault(x => x.MA_PHIM.Trim() == trimmed);
            if (p != null)
            {
                p.TEN_PHIM = phim.TEN_PHIM;
                p.THOILUONG = phim.THOILUONG;
                p.NGAYKHOICHIEU = phim.NGAYKHOICHIEU;
                p.MOTA = phim.MOTA;
                p.DAO_DIEN = phim.DAO_DIEN;
                p.DIEN_VIEN = phim.DIEN_VIEN;
                p.GIOI_HAN_TUOI = phim.GIOI_HAN_TUOI;
                p.TRANGTHAI = phim.TRANGTHAI;
                if (!string.IsNullOrEmpty(phim.POSTER))
                {
                    p.POSTER = phim.POSTER;
                }
                db.SaveChanges();
            }
        }

        public bool CanDeleteMovie(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string cleanId = id.Trim();
            return !db.LICHCHIEUx.Any(lc => lc.MA_PHIM.Trim() == cleanId);
        }

        public bool DeleteMovie(string id, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(id))
            {
                error = "Mã phim không hợp lệ.";
                return false;
            }

            string cleanId = id.Trim();
            if (!CanDeleteMovie(cleanId))
            {
                error = "Không thể xóa phim này vì đã có lịch chiếu trong hệ thống. Vui lòng chuyển trạng thái sang 'Ngừng chiếu' thay vì xóa.";
                return false;
            }

            var phim = db.PHIMs
                .Include(p => p.THELOAIs)
                .Include(p => p.DANHGIAs)
                .FirstOrDefault(p => p.MA_PHIM.Trim() == cleanId);

            if (phim == null)
            {
                error = "Không tìm thấy bộ phim cần xóa.";
                return false;
            }

            try
            {
                // 1. Gỡ bỏ liên kết N-N với Thể loại (Bảng liên kết PHIM_THELOAI)
                phim.THELOAIs.Clear();

                // 2. Xóa các đánh giá liên quan nếu có
                if (phim.DANHGIAs != null && phim.DANHGIAs.Any())
                {
                    db.DANHGIAs.RemoveRange(phim.DANHGIAs.ToList());
                }

                // 3. Xóa bản ghi phim
                db.PHIMs.Remove(phim);
                db.SaveChanges();
                return true;
            }
            catch (Exception ex)
            {
                error = "Lỗi khi xóa phim: " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message);
                return false;
            }
        }

        public void DeleteMovie(string id)
        {
            if (!DeleteMovie(id, out string error))
            {
                throw new InvalidOperationException(error);
            }
        }

        public string GenerateNextMovieId()
        {
            var allIds = db.PHIMs.Select(p => p.MA_PHIM).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("P", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(1), out int currId) && currId > maxId)
                {
                    maxId = currId;
                }
            }
            return "P" + (maxId + 1).ToString("D4");
        }

        public List<THELOAI> GetAllGenres()
        {
            return db.THELOAIs.OrderBy(t => t.TEN_THELOAI).ToList();
        }

        public THELOAI GetGenreById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.THELOAIs.FirstOrDefault(t => t.MA_THELOAI.Trim() == trimmed);
        }

        public void AddGenre(THELOAI genre)
        {
            if (genre.TEN_THELOAI != null) genre.TEN_THELOAI = genre.TEN_THELOAI.Trim();
            db.THELOAIs.Add(genre);
            db.SaveChanges();
        }

        public void UpdateGenre(THELOAI genre)
        {
            if (genre == null || string.IsNullOrWhiteSpace(genre.MA_THELOAI)) return;
            string trimmed = genre.MA_THELOAI.Trim();
            var tl = db.THELOAIs.FirstOrDefault(t => t.MA_THELOAI.Trim() == trimmed);
            if (tl != null)
            {
                tl.TEN_THELOAI = (genre.TEN_THELOAI ?? "").Trim();
                db.SaveChanges();
            }
        }

        public void DeleteGenre(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var theLoai = db.THELOAIs.FirstOrDefault(t => t.MA_THELOAI.Trim() == trimmed);
            if (theLoai != null)
            {
                db.THELOAIs.Remove(theLoai);
                db.SaveChanges();
            }
        }

        public string GenerateNextGenreId()
        {
            var allIds = db.THELOAIs.Select(t => t.MA_THELOAI).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("TL", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(2), out int curr) && curr > maxId)
                {
                    maxId = curr;
                }
            }
            return "TL" + (maxId + 1).ToString("D2");
        }

        public bool IsGenreNameExists(string name, string ignoreId = null)
        {
            string lowerName = (name ?? "").Trim().ToLower();
            var query = db.THELOAIs.Where(t => t.TEN_THELOAI != null && t.TEN_THELOAI.Trim().ToLower() == lowerName);
            if (!string.IsNullOrWhiteSpace(ignoreId))
            {
                string ign = ignoreId.Trim();
                query = query.Where(t => t.MA_THELOAI.Trim() != ign);
            }
            return query.Any();
        }
    }
}
