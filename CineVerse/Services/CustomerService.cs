using System;
using System.Collections.Generic;
using System.Linq;
using System.Data.Entity;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class CustomerService
    {
        private QL_VEPHIMEntities db;

        public CustomerService()
        {
            this.db = new QL_VEPHIMEntities();
        }

        public CustomerService(QL_VEPHIMEntities dbContext)
        {
            this.db = dbContext;
        }

        public List<KHACHHANG> GetAllCustomers()
        {
            return db.KHACHHANGs
                .Include(k => k.TAIKHOAN)
                .Include(k => k.TAIKHOAN.VAITROes)
                .OrderByDescending(k => k.TAIKHOAN.NGAYTAO)
                .ToList();
        }

        public KHACHHANG GetCustomerById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string trimmed = id.Trim();
            return db.KHACHHANGs
                .Include(k => k.TAIKHOAN)
                .Include(k => k.TAIKHOAN.VAITROes)
                .FirstOrDefault(k => k.MA_KHACHHANG.Trim() == trimmed);
        }

        public void UpdateCustomerRole(string id, string vaiTro)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(vaiTro)) return;
            string trimmed = id.Trim();
            var kh = db.KHACHHANGs
                .Include(k => k.TAIKHOAN)
                .Include(k => k.TAIKHOAN.VAITROes)
                .FirstOrDefault(k => k.MA_KHACHHANG.Trim() == trimmed);

            if (kh != null && kh.TAIKHOAN != null)
            {
                string vtTrim = vaiTro.Trim();
                var roleObj = db.VAITROes.ToList().FirstOrDefault(r =>
                    (r.MA_VAITRO != null && r.MA_VAITRO.Trim().Equals(vtTrim, StringComparison.OrdinalIgnoreCase)) ||
                    (r.TEN_VAITRO != null && r.TEN_VAITRO.Trim().Equals(vtTrim, StringComparison.OrdinalIgnoreCase)));
                if (roleObj == null)
                {
                    string normalizedId = vtTrim.ToUpperInvariant();
                    roleObj = new VAITRO
                    {
                        MA_VAITRO = normalizedId.Length > 20 ? normalizedId.Substring(0, 20) : normalizedId,
                        TEN_VAITRO = vtTrim.Length > 50 ? vtTrim.Substring(0, 50) : vtTrim
                    };
                    db.VAITROes.Add(roleObj);
                }

                kh.TAIKHOAN.VAITROes.Clear();
                kh.TAIKHOAN.VAITROes.Add(roleObj);
                db.SaveChanges();
            }
        }

        public void DeleteCustomer(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            string trimmed = id.Trim();
            var kh = db.KHACHHANGs
                .Include(k => k.TAIKHOAN)
                .Include(k => k.TAIKHOAN.VAITROes)
                .Include(k => k.DANHGIAs)
                .FirstOrDefault(k => k.MA_KHACHHANG.Trim() == trimmed);

            if (kh != null)
            {
                if (kh.DANHGIAs != null && kh.DANHGIAs.Any())
                {
                    db.DANHGIAs.RemoveRange(kh.DANHGIAs.ToList());
                }

                var tk = kh.TAIKHOAN;
                db.KHACHHANGs.Remove(kh);
                if (tk != null)
                {
                    tk.VAITROes.Clear();
                    db.TAIKHOANs.Remove(tk);
                }
                db.SaveChanges();
            }
        }

        public bool CanDeleteCustomer(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string trimmed = id.Trim();
            bool hasOrders = db.DONHANGs.Any(d => d.MA_KHACHHANG != null && d.MA_KHACHHANG.Trim() == trimmed);
            bool isStaff = db.NHANVIENs.Any(n => n.MA_NHANVIEN.Trim() == trimmed);
            bool isAdmin = db.TAIKHOANs.Any(t => t.MA_TAIKHOAN.Trim() == trimmed && t.VAITROes.Any(v => v.MA_VAITRO.Trim() == "ADMIN"));
            return !hasOrders && !isStaff && !isAdmin;
        }
    }
}
