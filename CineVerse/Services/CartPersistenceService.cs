using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Hosting;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;
using Newtonsoft.Json;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    /// <summary>
    /// Lưu trữ bền vững Giỏ hàng theo từng tài khoản (App_Data/Carts/{maTaiKhoan}.json)
    /// giúp giữ nguyên giỏ hàng sau khi đăng xuất / đăng nhập lại hoặc khởi động lại IIS Express.
    /// </summary>
    public static class CartPersistenceService
    {
        private static readonly object _fileLock = new object();

        private static string GetCartFilePath(string maTaiKhoan)
        {
            string safeId = new string((maTaiKhoan ?? "").Trim().Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray());
            if (string.IsNullOrEmpty(safeId)) return null;

            string baseDir = HostingEnvironment.MapPath("~/App_Data/Carts");
            if (string.IsNullOrEmpty(baseDir))
            {
                baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App_Data", "Carts");
            }
            if (!Directory.Exists(baseDir))
            {
                Directory.CreateDirectory(baseDir);
            }
            return Path.Combine(baseDir, safeId.ToUpperInvariant() + ".json");
        }

        public static List<GioHangItem> LoadCart(string maTaiKhoan)
        {
            string path = GetCartFilePath(maTaiKhoan);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return new List<GioHangItem>();
            }

            lock (_fileLock)
            {
                try
                {
                    string json = File.ReadAllText(path);
                    var items = JsonConvert.DeserializeObject<List<GioHangItem>>(json);
                    return items ?? new List<GioHangItem>();
                }
                catch
                {
                    return new List<GioHangItem>();
                }
            }
        }

        public static void SaveCart(string maTaiKhoan, List<GioHangItem> items)
        {
            string path = GetCartFilePath(maTaiKhoan);
            if (string.IsNullOrEmpty(path)) return;

            lock (_fileLock)
            {
                try
                {
                    if (items == null || !items.Any())
                    {
                        if (File.Exists(path)) File.Delete(path);
                        return;
                    }

                    string json = JsonConvert.SerializeObject(items, Formatting.Indented);
                    File.WriteAllText(path, json);
                }
                catch
                {
                    // Bỏ qua lỗi I/O để không gián đoạn phiên người dùng
                }
            }
        }

        public static List<GioHangItem> MergeCarts(List<GioHangItem> persisted, List<GioHangItem> guest)
        {
            var merged = new List<GioHangItem>();
            if (persisted != null) merged.AddRange(persisted);

            if (guest != null)
            {
                foreach (var g in guest)
                {
                    var existing = merged.FirstOrDefault(x => x.MaItem == g.MaItem);
                    if (existing != null)
                    {
                        if (existing.LoaiItem != "VE")
                        {
                            existing.SoLuong += g.SoLuong;
                        }
                    }
                    else
                    {
                        merged.Add(g);
                    }
                }
            }

            return merged;
        }
    }
}
