using System;
using System.Collections.Generic;
using System.Linq;
using System.Data.Entity;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class SeatService
    {
        private QL_VEPHIMEntities db;

        public SeatService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public SeatService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        public List<GHE> GetSeatsByRoom(string maPhong)
        {
            string trimmed = (maPhong ?? "").Trim();
            return db.GHEs.Include(g => g.LOAIGHE).Where(g => g.MA_PHONG.Trim() == trimmed).ToList();
        }

        public List<string> GetBookedSeatIds(string maLichChieu)
        {
            string trimmed = (maLichChieu ?? "").Trim();
            return db.VEs
                .Where(v => v.MA_LICHCHIEU.Trim() == trimmed && v.TRANGTHAI != "Đã hủy")
                .Select(v => v.MA_GHE)
                .ToList()
                .Where(id => !string.IsNullOrEmpty(id))
                .Select(id => id.Trim().ToUpper())
                .Distinct()
                .ToList();
        }

        public List<GHE> GetSeatsByIds(List<string> seatIds)
        {
            if (seatIds == null || !seatIds.Any()) return new List<GHE>();
            var trimmedIds = seatIds.Where(s => !string.IsNullOrEmpty(s)).Select(s => s.Trim()).ToList();
            return db.GHEs.Include(g => g.LOAIGHE).Where(g => trimmedIds.Contains(g.MA_GHE.Trim())).ToList();
        }

        public GHE GetSeatById(string maGhe)
        {
            string trimmed = (maGhe ?? "").Trim();
            return db.GHEs.Include(g => g.LOAIGHE).FirstOrDefault(g => g.MA_GHE.Trim() == trimmed);
        }
    }
}
