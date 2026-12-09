using System;
using System.Collections.Generic;
using System.Linq;
using System.Data.Entity;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class ScheduleService
    {
        private QL_VEPHIMEntities db;

        public ScheduleService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public ScheduleService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        // ========================== LICHCHIEU ==========================
        public List<LICHCHIEU> GetAllSchedules(string maPhim = null)
        {
            var lichchieus = db.LICHCHIEUx
                .Include(l => l.PHIM)
                .Include(l => l.PHONGCHIEU.RAPCHIEU)
                .Include(l => l.KHUNGGIO)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(maPhim))
            {
                string phimTrim = maPhim.Trim();
                lichchieus = lichchieus.Where(l => l.MA_PHIM.Trim() == phimTrim);
            }

            return lichchieus.OrderByDescending(l => l.NGAYCHIEU).ThenBy(l => l.MA_KHUNGGIO).ToList();
        }

        public LICHCHIEU GetScheduleById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.LICHCHIEUx
                .Include(l => l.PHIM)
                .Include(l => l.PHONGCHIEU.RAPCHIEU)
                .Include(l => l.KHUNGGIO)
                .FirstOrDefault(l => l.MA_LICHCHIEU.Trim() == trimmed);
        }

        public void AddSchedule(LICHCHIEU lichChieu)
        {
            if (lichChieu.MA_PHIM != null) lichChieu.MA_PHIM = lichChieu.MA_PHIM.Trim();
            if (lichChieu.MA_PHONG != null) lichChieu.MA_PHONG = lichChieu.MA_PHONG.Trim();
            if (lichChieu.MA_KHUNGGIO != null) lichChieu.MA_KHUNGGIO = lichChieu.MA_KHUNGGIO.Trim();
            db.LICHCHIEUx.Add(lichChieu);
            db.SaveChanges();
        }

        public void UpdateSchedule(LICHCHIEU lichChieu)
        {
            if (lichChieu == null || string.IsNullOrWhiteSpace(lichChieu.MA_LICHCHIEU)) return;
            string trimmed = lichChieu.MA_LICHCHIEU.Trim();
            var l = db.LICHCHIEUx.FirstOrDefault(x => x.MA_LICHCHIEU.Trim() == trimmed);
            if (l != null)
            {
                l.MA_PHIM = (lichChieu.MA_PHIM ?? "").Trim();
                l.MA_PHONG = (lichChieu.MA_PHONG ?? "").Trim();
                l.MA_KHUNGGIO = (lichChieu.MA_KHUNGGIO ?? "").Trim();
                l.NGAYCHIEU = lichChieu.NGAYCHIEU;
                l.GIATVE_PHUTROI = lichChieu.GIATVE_PHUTROI;
                db.SaveChanges();
            }
        }

        public void DeleteSchedule(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var l = db.LICHCHIEUx.FirstOrDefault(x => x.MA_LICHCHIEU.Trim() == trimmed);
            if (l != null)
            {
                db.LICHCHIEUx.Remove(l);
                db.SaveChanges();
            }
        }

        public string GenerateNextScheduleId()
        {
            var allIds = db.LICHCHIEUx.Select(l => l.MA_LICHCHIEU).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("LC", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(2), out int currId) && currId > maxId)
                {
                    maxId = currId;
                }
            }
            return "LC" + (maxId + 1).ToString("D3");
        }

        public bool IsDuplicateSchedule(string maPhong, string maKhungGio, DateTime? ngayChieu, string excludeId = null)
        {
            if (string.IsNullOrWhiteSpace(maPhong) || string.IsNullOrWhiteSpace(maKhungGio) || !ngayChieu.HasValue)
                return false;

            string phongTrim = maPhong.Trim();
            string kgTrim = maKhungGio.Trim();
            DateTime targetDate = ngayChieu.Value.Date;

            var query = db.LICHCHIEUx.Where(l =>
                l.MA_PHONG.Trim() == phongTrim &&
                l.MA_KHUNGGIO.Trim() == kgTrim &&
                DbFunctions.TruncateTime(l.NGAYCHIEU) == targetDate);

            if (!string.IsNullOrWhiteSpace(excludeId))
            {
                string exTrim = excludeId.Trim();
                query = query.Where(l => l.MA_LICHCHIEU.Trim() != exTrim);
            }

            return query.Any();
        }

        public bool CanDeleteSchedule(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            bool hasTickets = db.VEs.Any(v => v.MA_LICHCHIEU.Trim() == trimmed);
            bool hasOrders = db.DONHANGs.Any(d => d.MA_LICHCHIEU != null && d.MA_LICHCHIEU.Trim() == trimmed);
            return !hasTickets && !hasOrders;
        }

        // ========================== KHUNGGIO ==========================
        public List<KHUNGGIO> GetAllTimeSlots()
        {
            return db.KHUNGGIOs.OrderBy(k => k.GIOBATDAU).ToList();
        }

        public KHUNGGIO GetTimeSlotById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.KHUNGGIOs.FirstOrDefault(k => k.MA_KHUNGGIO.Trim() == trimmed);
        }

        public bool IsDuplicateTimeSlot(TimeSpan start, TimeSpan end, string excludeId = null)
        {
            var query = db.KHUNGGIOs.Where(k => k.GIOBATDAU == start && k.GIOKETTHUC == end);
            if (!string.IsNullOrWhiteSpace(excludeId))
            {
                string exTrim = excludeId.Trim();
                query = query.Where(k => k.MA_KHUNGGIO.Trim() != exTrim);
            }
            return query.Any();
        }

        public void AddTimeSlot(string gioBatDau, string gioKetThuc)
        {
            var allIds = db.KHUNGGIOs.Select(k => k.MA_KHUNGGIO).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string i = (raw ?? "").Trim();
                if (i.StartsWith("KG", StringComparison.OrdinalIgnoreCase) && int.TryParse(i.Substring(2), out int cur) && cur > maxId)
                {
                    maxId = cur;
                }
            }
            string maKg = "KG" + (maxId + 1).ToString("D2");

            TimeSpan tsBatDau = TimeSpan.Parse(gioBatDau);
            TimeSpan tsKetThuc = TimeSpan.Parse(gioKetThuc);

            var kg = new KHUNGGIO
            {
                MA_KHUNGGIO = maKg,
                GIOBATDAU = tsBatDau,
                GIOKETTHUC = tsKetThuc
            };
            db.KHUNGGIOs.Add(kg);
            db.SaveChanges();
        }

        public void UpdateTimeSlot(string id, string gioBatDau, string gioKetThuc)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var kg = db.KHUNGGIOs.FirstOrDefault(k => k.MA_KHUNGGIO.Trim() == trimmed);
            if (kg != null)
            {
                kg.GIOBATDAU = TimeSpan.Parse(gioBatDau);
                kg.GIOKETTHUC = TimeSpan.Parse(gioKetThuc);
                db.SaveChanges();
            }
        }

        public void DeleteTimeSlot(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var kg = db.KHUNGGIOs.FirstOrDefault(k => k.MA_KHUNGGIO.Trim() == trimmed);
            if (kg != null)
            {
                db.KHUNGGIOs.Remove(kg);
                db.SaveChanges();
            }
        }

        public bool CanDeleteTimeSlot(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            return !db.LICHCHIEUx.Any(l => l.MA_KHUNGGIO.Trim() == trimmed);
        }
    }
}
