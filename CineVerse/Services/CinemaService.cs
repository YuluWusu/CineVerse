using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class CinemaService
    {
        private QL_VEPHIMEntities db;

        public CinemaService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public CinemaService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        // ========================== RAPCHIEU ==========================
        public List<RAPCHIEU> GetAllCinemas()
        {
            return db.RAPCHIEUx.OrderBy(r => r.MA_RAP).ToList();
        }

        public RAPCHIEU GetCinemaById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.RAPCHIEUx.FirstOrDefault(r => r.MA_RAP.Trim() == trimmed);
        }

        public void AddCinema(RAPCHIEU rap)
        {
            if (rap.TEN_RAP != null) rap.TEN_RAP = rap.TEN_RAP.Trim();
            if (rap.DIACHI != null) rap.DIACHI = rap.DIACHI.Trim();
            db.RAPCHIEUx.Add(rap);
            db.SaveChanges();
        }

        public void UpdateCinema(RAPCHIEU rap)
        {
            if (rap == null || string.IsNullOrWhiteSpace(rap.MA_RAP)) return;
            string trimmed = rap.MA_RAP.Trim();
            var r = db.RAPCHIEUx.FirstOrDefault(x => x.MA_RAP.Trim() == trimmed);
            if (r != null)
            {
                r.TEN_RAP = (rap.TEN_RAP ?? "").Trim();
                r.DIACHI = rap.DIACHI != null ? rap.DIACHI.Trim() : null;
                r.SO_PHONG_TOIDA = rap.SO_PHONG_TOIDA;
                db.SaveChanges();
            }
        }

        public void DeleteCinema(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var r = db.RAPCHIEUx.FirstOrDefault(x => x.MA_RAP.Trim() == trimmed);
            if (r != null)
            {
                db.RAPCHIEUx.Remove(r);
                db.SaveChanges();
            }
        }

        public string GenerateNextCinemaId()
        {
            var allIds = db.RAPCHIEUx.Select(r => r.MA_RAP).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.Length >= 2 && (id.StartsWith("A") || id.StartsWith("R")))
                {
                    if (int.TryParse(id.Substring(1), out int num) && num > maxId)
                    {
                        maxId = num;
                    }
                }
            }
            string candidate;
            do
            {
                maxId++;
                candidate = "A" + maxId.ToString("D2");
            } while (allIds.Any(x => (x ?? "").Trim().Equals(candidate, StringComparison.OrdinalIgnoreCase)));
            return candidate;
        }

        public bool CanDeleteCinema(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            bool hasRooms = db.PHONGCHIEUx.Any(p => p.MA_RAP.Trim() == trimmed);
            bool hasStaff = db.NHANVIENs.Any(n => n.MA_RAP != null && n.MA_RAP.Trim() == trimmed);
            return !hasRooms && !hasStaff;
        }

        // ========================== PHONGCHIEU ==========================
        public List<PHONGCHIEU> GetAllRooms(string idRap = null)
        {
            var phongs = db.PHONGCHIEUx.Include(p => p.RAPCHIEU).AsQueryable();
            if (!string.IsNullOrWhiteSpace(idRap))
            {
                string rapTrim = idRap.Trim();
                phongs = phongs.Where(p => p.MA_RAP.Trim() == rapTrim);
            }
            return phongs.OrderBy(p => p.MA_RAP).ThenBy(p => p.MA_PHONG).ToList();
        }

        public PHONGCHIEU GetRoomById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.PHONGCHIEUx.Include(p => p.RAPCHIEU).FirstOrDefault(p => p.MA_PHONG.Trim() == trimmed);
        }

        /// <summary>
        /// Tạo phòng chiếu mới và tự động sinh sơ đồ ghế thực tế (hàng đầu Thường, hàng giữa VIP, 1-2 hàng cuối Ghế đôi Sweetbox)
        /// bằng khóa ngoại LOAIGHE hợp lệ (LG01/LG02/LG03) trong 1 lần SaveChanges duy nhất.
        /// </summary>
        public void AddRoomAndGenerateSeats(PHONGCHIEU phong)
        {
            int maxRows = Math.Max(1, Math.Min(15, phong.SO_HANG ?? 10));
            int maxCols = Math.Max(4, Math.Min(18, phong.SO_COT ?? 12));
            phong.SO_HANG = maxRows;
            phong.SO_COT = maxCols;
            if (phong.TEN_PHONG != null) phong.TEN_PHONG = phong.TEN_PHONG.Trim();
            if (phong.MA_RAP != null) phong.MA_RAP = phong.MA_RAP.Trim();

            db.PHONGCHIEUx.Add(phong);
            db.SaveChanges();

            // Lấy mã loại ghế thực tế trong CSDL (tránh hardcode sai tên gây lỗi FK)
            var seatTypes = db.LOAIGHEs.ToList();
            string maThuong = seatTypes.FirstOrDefault(l => l.TEN_LOAIGHE != null && l.TEN_LOAIGHE.Trim() == "Thường")?.MA_LOAIGHE?.Trim() ?? "LG01";
            string maVip = seatTypes.FirstOrDefault(l => l.TEN_LOAIGHE != null && l.TEN_LOAIGHE.Trim() == "VIP")?.MA_LOAIGHE?.Trim() ?? maThuong;
            string maDoi = seatTypes.FirstOrDefault(l => l.TEN_LOAIGHE != null && l.TEN_LOAIGHE.Contains("Đôi"))?.MA_LOAIGHE?.Trim() ?? maVip;

            // Tính max numeric ID của bảng GHE một lần duy nhất trong bộ nhớ
            var allSeatIds = db.GHEs.Select(g => g.MA_GHE).ToList();
            int nextGheId = 0;
            foreach (var raw in allSeatIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("G", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(1), out int cur) && cur > nextGheId)
                {
                    nextGheId = cur;
                }
            }

            char[] rows = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O' };
            int standardRows = maxRows >= 8 ? 3 : (maxRows >= 5 ? 2 : 1);
            int coupleRows = (maxRows >= 6 && maxCols % 2 == 0) ? (maxRows >= 10 ? 2 : 1) : 0;

            var newSeats = new List<GHE>();
            for (int r = 0; r < maxRows && r < rows.Length; r++)
            {
                string maLoaiHang;
                if (r < standardRows)
                {
                    maLoaiHang = maThuong;
                }
                else if (coupleRows > 0 && r >= maxRows - coupleRows)
                {
                    maLoaiHang = maDoi;
                }
                else
                {
                    maLoaiHang = maVip;
                }

                for (int c = 1; c <= maxCols; c++)
                {
                    nextGheId++;
                    newSeats.Add(new GHE
                    {
                        MA_GHE = "G" + nextGheId.ToString("D4"),
                        MA_PHONG = phong.MA_PHONG.Trim(),
                        SOGHE = rows[r].ToString() + c.ToString(),
                        MA_LOAIGHE = maLoaiHang,
                        SO_HANG = r + 1,
                        SO_COT = c
                    });
                }
            }

            db.GHEs.AddRange(newSeats);
            db.SaveChanges();
        }

        public void UpdateRoom(PHONGCHIEU phong)
        {
            if (phong == null || string.IsNullOrWhiteSpace(phong.MA_PHONG)) return;
            string trimmed = phong.MA_PHONG.Trim();
            var p = db.PHONGCHIEUx.FirstOrDefault(x => x.MA_PHONG.Trim() == trimmed);
            if (p != null)
            {
                p.TEN_PHONG = (phong.TEN_PHONG ?? "").Trim();
                p.MA_RAP = (phong.MA_RAP ?? "").Trim();
                p.SO_HANG = phong.SO_HANG;
                p.SO_COT = phong.SO_COT;
                db.SaveChanges();
            }
        }

        public void DeleteRoom(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var p = db.PHONGCHIEUx.FirstOrDefault(x => x.MA_PHONG.Trim() == trimmed);
            if (p != null)
            {
                var ghes = db.GHEs.Where(g => g.MA_PHONG.Trim() == trimmed).ToList();
                db.GHEs.RemoveRange(ghes);
                db.PHONGCHIEUx.Remove(p);
                db.SaveChanges();
            }
        }

        public string GenerateNextRoomId()
        {
            var allIds = db.PHONGCHIEUx.Select(p => p.MA_PHONG).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("PR", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(2), out int cur) && cur > maxId)
                {
                    maxId = cur;
                }
            }
            string candidate;
            do
            {
                maxId++;
                candidate = "PR" + maxId.ToString("D2");
            } while (allIds.Any(x => (x ?? "").Trim().Equals(candidate, StringComparison.OrdinalIgnoreCase)));
            return candidate;
        }

        public bool CanDeleteRoom(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            bool hasSchedules = db.LICHCHIEUx.Any(l => l.MA_PHONG.Trim() == trimmed);
            bool hasTickets = db.VEs.Any(v => v.GHE != null && v.GHE.MA_PHONG.Trim() == trimmed);
            return !hasSchedules && !hasTickets;
        }

        // ========================== LOAIGHE ==========================
        public List<LOAIGHE> GetAllSeatTypes()
        {
            return db.LOAIGHEs.OrderBy(l => l.MA_LOAIGHE).ToList();
        }

        public LOAIGHE GetSeatTypeById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.LOAIGHEs.FirstOrDefault(l => l.MA_LOAIGHE.Trim() == trimmed);
        }

        public void AddSeatType(LOAIGHE loaiGhe)
        {
            if (loaiGhe.TEN_LOAIGHE != null) loaiGhe.TEN_LOAIGHE = loaiGhe.TEN_LOAIGHE.Trim();
            db.LOAIGHEs.Add(loaiGhe);
            db.SaveChanges();
        }

        public void UpdateSeatType(LOAIGHE loaiGhe)
        {
            if (loaiGhe == null || string.IsNullOrWhiteSpace(loaiGhe.MA_LOAIGHE)) return;
            string trimmed = loaiGhe.MA_LOAIGHE.Trim();
            var existing = db.LOAIGHEs.FirstOrDefault(l => l.MA_LOAIGHE.Trim() == trimmed);
            if (existing != null)
            {
                existing.TEN_LOAIGHE = (loaiGhe.TEN_LOAIGHE ?? "").Trim();
                existing.GIATVE = loaiGhe.GIATVE;
                db.SaveChanges();
            }
        }

        public void DeleteSeatType(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var lg = db.LOAIGHEs.FirstOrDefault(l => l.MA_LOAIGHE.Trim() == trimmed);
            if (lg != null)
            {
                db.LOAIGHEs.Remove(lg);
                db.SaveChanges();
            }
        }

        public string GenerateNextSeatTypeId()
        {
            var allIds = db.LOAIGHEs.Select(l => l.MA_LOAIGHE).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("LG", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(2), out int curr) && curr > maxId)
                {
                    maxId = curr;
                }
            }
            return "LG" + (maxId + 1).ToString("D2");
        }

        public bool IsSeatTypeNameExists(string name, string ignoreId = null)
        {
            string lowerName = (name ?? "").Trim().ToLower();
            var query = db.LOAIGHEs.Where(l => l.TEN_LOAIGHE != null && l.TEN_LOAIGHE.Trim().ToLower() == lowerName);
            if (!string.IsNullOrWhiteSpace(ignoreId))
            {
                string ign = ignoreId.Trim();
                query = query.Where(l => l.MA_LOAIGHE.Trim() != ign);
            }
            return query.Any();
        }

        public bool CanDeleteSeatType(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            return !db.GHEs.Any(g => g.MA_LOAIGHE.Trim() == trimmed);
        }
    }
}
