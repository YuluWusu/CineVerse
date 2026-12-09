using System;
using System.Collections.Generic;
using System.Linq;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class PromotionService
    {
        private QL_VEPHIMEntities db;

        public PromotionService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public PromotionService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        public List<KHUYENMAI> GetAllPromotions()
        {
            return db.KHUYENMAIs.OrderByDescending(k => k.NGAYBATDAU).ToList();
        }

        public KHUYENMAI GetPromotionById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            string trimmed = id.Trim();
            return db.KHUYENMAIs.FirstOrDefault(k => k.MA_KM.Trim() == trimmed);
        }

        public void AddPromotion(KHUYENMAI km)
        {
            km.TEN_KM = (km.TEN_KM ?? "").Trim();
            km.MA_CODE = (km.MA_CODE ?? "").ToUpper().Trim();
            if (string.IsNullOrWhiteSpace(km.TRANGTHAI))
                km.TRANGTHAI = "HoatDong";
            km.SO_LUOT_DADUNG = 0;

            db.KHUYENMAIs.Add(km);
            db.SaveChanges();
        }

        public void UpdatePromotion(KHUYENMAI km)
        {
            if (km == null || string.IsNullOrWhiteSpace(km.MA_KM)) return;
            string trimmed = km.MA_KM.Trim();
            var existing = db.KHUYENMAIs.FirstOrDefault(k => k.MA_KM.Trim() == trimmed);
            if (existing != null)
            {
                existing.TEN_KM = (km.TEN_KM ?? "").Trim();
                existing.MA_CODE = (km.MA_CODE ?? "").ToUpper().Trim();
                existing.GIAMGIA_PHANTRAM = km.GIAMGIA_PHANTRAM;
                existing.GIAMGIA_TOIDA = km.GIAMGIA_TOIDA;
                existing.NGAYBATDAU = km.NGAYBATDAU;
                existing.NGAYKETTHUC = km.NGAYKETTHUC;
                existing.SO_LUOT_TOIDA = km.SO_LUOT_TOIDA;
                existing.MOTA = km.MOTA;
                existing.TRANGTHAI = string.IsNullOrWhiteSpace(km.TRANGTHAI) ? "HoatDong" : km.TRANGTHAI.Trim();
                db.SaveChanges();
            }
        }

        public bool CanDeletePromotion(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            return !db.DONHANGs.Any(d => d.MA_KM != null && d.MA_KM.Trim() == trimmed);
        }

        public void DeletePromotion(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            string trimmed = id.Trim();
            var km = db.KHUYENMAIs.FirstOrDefault(k => k.MA_KM.Trim() == trimmed);
            if (km != null)
            {
                db.KHUYENMAIs.Remove(km);
                db.SaveChanges();
            }
        }

        public string GenerateNextPromotionId()
        {
            var allIds = db.KHUYENMAIs.Select(k => k.MA_KM).ToList();
            int maxId = 0;
            foreach (var raw in allIds)
            {
                string id = (raw ?? "").Trim();
                if (id.StartsWith("KM", StringComparison.OrdinalIgnoreCase) && int.TryParse(id.Substring(2), out int cur) && cur > maxId)
                {
                    maxId = cur;
                }
            }
            return "KM" + (maxId + 1).ToString("D3");
        }

        public bool IsCodeExists(string code, string ignoreId = null)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;
            var upperCode = code.ToUpper().Trim();
            var query = db.KHUYENMAIs.Where(k => k.MA_CODE != null && k.MA_CODE.Trim().ToUpper() == upperCode);
            if (!string.IsNullOrWhiteSpace(ignoreId))
            {
                string ign = ignoreId.Trim();
                query = query.Where(k => k.MA_KM.Trim() != ign);
            }
            return query.Any();
        }

        public KHUYENMAI ValidatePromotionCode(string maCode)
        {
            if (string.IsNullOrWhiteSpace(maCode)) return null;

            var upperCode = maCode.ToUpper().Trim();
            return db.KHUYENMAIs.FirstOrDefault(k =>
                k.MA_CODE != null &&
                k.MA_CODE.Trim().ToUpper() == upperCode &&
                k.TRANGTHAI == "HoatDong" &&
                k.NGAYBATDAU <= DateTime.Now &&
                k.NGAYKETTHUC >= DateTime.Now);
        }
    }
}
