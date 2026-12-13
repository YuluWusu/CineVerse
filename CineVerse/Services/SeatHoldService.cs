using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using DoAn_QuanLyVeXemPhimTrucTiep.Models;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    /// <summary>
    /// Thông tin giữ ghế tạm thời trong bộ nhớ.
    /// </summary>
    public class SeatHoldItem
    {
        public string MaLichChieu { get; set; }
        public string MaGhe { get; set; }
        public string HolderId { get; set; }
        public DateTime HoldTime { get; set; }
        public DateTime ExpireAt { get; set; }

        public bool IsExpired => DateTime.Now >= ExpireAt;

        public int RemainingSeconds
        {
            get
            {
                var diff = (int)(ExpireAt - DateTime.Now).TotalSeconds;
                return diff > 0 ? diff : 0;
            }
        }
    }

    /// <summary>
    /// Service quản lý Giữ ghế Tạm thời theo Thời gian thực (Real-time Seat Locking).
    /// Thiết kế Singleton, Thread-Safe với ConcurrentDictionary, tự động giải phóng ghế sau 7 phút.
    /// </summary>
    public class SeatHoldService
    {
        private static readonly Lazy<SeatHoldService> _instance = new Lazy<SeatHoldService>(() => new SeatHoldService());
        public static SeatHoldService Instance => _instance.Value;

        // Thời gian giữ ghế mặc định: 7 phút (420 giây)
        public const int DEFAULT_HOLD_MINUTES = 7;

        // Key: $"{MaLichChieu.Trim()}_{MaGhe.Trim()}" -> SeatHoldItem
        private readonly ConcurrentDictionary<string, SeatHoldItem> _holds = new ConcurrentDictionary<string, SeatHoldItem>();

        private readonly object _lockObj = new object();

        private SeatHoldService() { }

        private string BuildKey(string maLichChieu, string maGhe)
        {
            return $"{maLichChieu.Trim().ToUpper()}_{maGhe.Trim().ToUpper()}";
        }

        /// <summary>
        /// Dọn dẹp các ghế đã hết hạn giữ.
        /// </summary>
        public void CleanupExpired()
        {
            lock (_lockObj)
            {
                var now = DateTime.Now;
                foreach (var kvp in _holds)
                {
                    if (kvp.Value.ExpireAt <= now)
                    {
                        _holds.TryRemove(kvp.Key, out _);
                    }
                }
            }
        }

        /// <summary>
        /// Khóa nguyên tử (Atomic Check-and-Lock) danh sách ghế cho một phiên (Session/Khách hàng).
        /// </summary>
        public bool HoldSeats(string maLichChieu, IEnumerable<string> seatIds, string holderId, out string errorMessage, out int remainingSeconds)
        {
            errorMessage = string.Empty;
            remainingSeconds = 0;

            if (string.IsNullOrWhiteSpace(maLichChieu) || seatIds == null || string.IsNullOrWhiteSpace(holderId))
            {
                errorMessage = "Thông tin suất chiếu hoặc ghế không hợp lệ.";
                return false;
            }

            var cleanSeats = seatIds.Where(s => !string.IsNullOrWhiteSpace(s))
                                    .Select(s => s.Trim().ToUpper())
                                    .Distinct()
                                    .ToList();

            if (!cleanSeats.Any())
            {
                errorMessage = "Vui lòng chọn ít nhất một ghế.";
                return false;
            }

            maLichChieu = maLichChieu.Trim().ToUpper();
            holderId = holderId.Trim();

            lock (_lockObj)
            {
                CleanupExpired();

                // 1. Kiểm tra xem có ghế nào đang bị người khác giữ không
                var conflictingSeats = new List<string>();
                foreach (var maGhe in cleanSeats)
                {
                    string key = BuildKey(maLichChieu, maGhe);
                    if (_holds.TryGetValue(key, out var existingHold))
                    {
                        if (!existingHold.IsExpired && !string.Equals(existingHold.HolderId, holderId, StringComparison.OrdinalIgnoreCase))
                        {
                            conflictingSeats.Add(maGhe);
                        }
                    }
                }

                if (conflictingSeats.Any())
                {
                    errorMessage = $"Rất tiếc! Ghế [{string.Join(", ", conflictingSeats)}] vừa được khách hàng khác giữ chỗ. Vui lòng chọn ghế khác.";
                    return false;
                }

                // 2. Nhả những ghế cũ của holderId ở suất chiếu này mà không nằm trong danh sách mới
                var currentKeysOfHolder = _holds.Where(kvp => kvp.Value.MaLichChieu == maLichChieu &&
                                                              string.Equals(kvp.Value.HolderId, holderId, StringComparison.OrdinalIgnoreCase))
                                                .Select(kvp => kvp.Key)
                                                .ToList();

                var newKeys = cleanSeats.Select(s => BuildKey(maLichChieu, s)).ToHashSet();

                foreach (var oldKey in currentKeysOfHolder)
                {
                    if (!newKeys.Contains(oldKey))
                    {
                        _holds.TryRemove(oldKey, out _);
                    }
                }

                // 3. Cấp mới hoặc gia hạn 7 phút cho các ghế được chọn
                var now = DateTime.Now;
                var expireAt = now.AddMinutes(DEFAULT_HOLD_MINUTES);

                foreach (var maGhe in cleanSeats)
                {
                    string key = BuildKey(maLichChieu, maGhe);
                    var holdItem = new SeatHoldItem
                    {
                        MaLichChieu = maLichChieu,
                        MaGhe = maGhe,
                        HolderId = holderId,
                        HoldTime = now,
                        ExpireAt = expireAt
                    };
                    _holds.AddOrUpdate(key, holdItem, (k, old) => holdItem);
                }

                remainingSeconds = (int)(expireAt - now).TotalSeconds;
                return true;
            }
        }

        /// <summary>
        /// Lấy danh sách các ghế đang bị người khác giữ và ghế do chính mình giữ.
        /// </summary>
        public void GetSeatHoldStatus(
            string maLichChieu,
            string currentHolderId,
            out List<string> otherHeldSeats,
            out List<string> myHeldSeats,
            out int myRemainingSeconds)
        {
            otherHeldSeats = new List<string>();
            myHeldSeats = new List<string>();
            myRemainingSeconds = 0;

            if (string.IsNullOrWhiteSpace(maLichChieu)) return;
            maLichChieu = maLichChieu.Trim().ToUpper();
            currentHolderId = currentHolderId?.Trim() ?? string.Empty;

            lock (_lockObj)
            {
                CleanupExpired();

                var holdsForShow = _holds.Values.Where(h => h.MaLichChieu == maLichChieu && !h.IsExpired).ToList();

                foreach (var hold in holdsForShow)
                {
                    if (!string.IsNullOrEmpty(currentHolderId) &&
                        string.Equals(hold.HolderId, currentHolderId, StringComparison.OrdinalIgnoreCase))
                    {
                        myHeldSeats.Add(hold.MaGhe);
                        if (hold.RemainingSeconds > myRemainingSeconds)
                        {
                            myRemainingSeconds = hold.RemainingSeconds;
                        }
                    }
                    else
                    {
                        otherHeldSeats.Add(hold.MaGhe);
                    }
                }
            }
        }

        /// <summary>
        /// Lấy số giây còn lại của phiên giữ ghế hiện tại.
        /// </summary>
        public int GetRemainingSeconds(string maLichChieu, string holderId)
        {
            if (string.IsNullOrWhiteSpace(maLichChieu) || string.IsNullOrWhiteSpace(holderId))
                return 0;

            maLichChieu = maLichChieu.Trim().ToUpper();
            holderId = holderId.Trim();

            lock (_lockObj)
            {
                CleanupExpired();

                var maxRemaining = _holds.Values
                    .Where(h => h.MaLichChieu == maLichChieu &&
                                string.Equals(h.HolderId, holderId, StringComparison.OrdinalIgnoreCase) &&
                                !h.IsExpired)
                    .Select(h => h.RemainingSeconds)
                    .DefaultIfEmpty(0)
                    .Max();

                return maxRemaining;
            }
        }

        /// <summary>
        /// Giải phóng (nhả) toàn bộ ghế của một khách hàng trong một suất chiếu.
        /// </summary>
        public void ReleaseSeats(string maLichChieu, string holderId)
        {
            if (string.IsNullOrWhiteSpace(maLichChieu) || string.IsNullOrWhiteSpace(holderId))
                return;

            maLichChieu = maLichChieu.Trim().ToUpper();
            holderId = holderId.Trim();

            lock (_lockObj)
            {
                var keysToRemove = _holds.Where(kvp => kvp.Value.MaLichChieu == maLichChieu &&
                                                       string.Equals(kvp.Value.HolderId, holderId, StringComparison.OrdinalIgnoreCase))
                                         .Select(kvp => kvp.Key)
                                         .ToList();

                foreach (var k in keysToRemove)
                {
                    _holds.TryRemove(k, out _);
                }
            }
        }

        /// <summary>
        /// Giới hạn số ghế tối đa cho 1 lần đặt vé (chuẩn rạp chiếu phim: tối đa 8 ghế/giao dịch).
        /// </summary>
        public const int MAX_SEATS_PER_BOOKING = 8;

        /// <summary>
        /// Tính các vị trí lối đi dọc (cột bắt đầu một block mới) để đồng bộ giữa UI sơ đồ ghế và thuật toán kiểm tra ghế mồ côi.
        /// Ví dụ: 16 cột -> 4-8-4 (lối đi sau cột 4 và 12); 14 cột -> 3-8-3 (sau cột 3 và 11); 12 cột -> 3-6-3 (sau cột 3 và 9).
        /// </summary>
        public static HashSet<int> GetAisleAfterColumns(int maxCols)
        {
            var aisles = new HashSet<int>();
            if (maxCols >= 16)
            {
                aisles.Add(4);
                aisles.Add(maxCols - 4);
            }
            else if (maxCols >= 12)
            {
                aisles.Add(3);
                aisles.Add(maxCols - 3);
            }
            else if (maxCols >= 8)
            {
                aisles.Add(maxCols / 2);
            }
            return aisles;
        }

        /// <summary>
        /// Kiểm tra toàn diện quy tắc chọn ghế rạp chiếu phim:
        /// 1. Giới hạn tối đa 8 ghế / 1 lần đặt.
        /// 2. Ghế đôi (Sweetbox) bắt buộc chọn theo đúng cặp 2 ghế liền kề (cột lẻ + cột chẵn kế tiếp).
        /// 3. Các ghế mới chọn trong cùng 1 hàng (trong cùng một khối ghế) phải nằm liền kề nhau (không nhảy cóc bỏ trống ghế ở giữa).
        /// 4. Không để trống duy nhất 1 ghế lẻ mồ côi (Single-seat gap) sát rìa/lối đi hoặc kẹp giữa 2 ghế đã chiếm.
        /// </summary>
        public static bool ValidateSeatRules(
            IEnumerable<GHE> allSeatsInRoom,
            IEnumerable<string> selectedSeatIds,
            IEnumerable<string> soldOrHeldSeatIds,
            out string warningMessage)
        {
            warningMessage = string.Empty;

            if (allSeatsInRoom == null || selectedSeatIds == null)
            {
                return true;
            }

            var selectedSet = new HashSet<string>(
                selectedSeatIds.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().ToUpper()));
            if (!selectedSet.Any())
            {
                return true;
            }

            // 1. Giới hạn số lượng ghế tối đa trong 1 lần đặt
            if (selectedSet.Count > MAX_SEATS_PER_BOOKING)
            {
                warningMessage = $"Mỗi lần đặt chỉ được chọn tối đa {MAX_SEATS_PER_BOOKING} ghế (bạn đang chọn {selectedSet.Count} ghế). Nếu đặt cho đoàn đông, vui lòng chia thành nhiều lượt hoặc liên hệ quầy vé.";
                return false;
            }

            var roomSeatList = allSeatsInRoom.ToList();
            var soldOrHeldSet = new HashSet<string>(
                (soldOrHeldSeatIds ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim().ToUpper()));

            int maxCols = roomSeatList.Any() ? roomSeatList.Max(g => g.SO_COT) : 0;
            var aisleAfterCols = GetAisleAfterColumns(maxCols);

            // 2. Kiểm tra quy tắc Ghế Đôi (Sweetbox): bắt buộc đi theo đúng cặp liền kề (1-2, 3-4, 5-6...)
            var seatsByRow = roomSeatList.GroupBy(g => g.SO_HANG).OrderBy(g => g.Key).ToList();

            foreach (var rowGroup in seatsByRow)
            {
                var rowSeats = rowGroup.OrderBy(g => g.SO_COT).ToList();
                var coupleSeatsInRow = rowSeats
                    .Where(g => (g.MA_LOAIGHE != null && g.MA_LOAIGHE.Trim() == "LG03") ||
                                (g.LOAIGHE != null && g.LOAIGHE.TEN_LOAIGHE != null && g.LOAIGHE.TEN_LOAIGHE.Contains("Đôi")))
                    .ToList();

                if (coupleSeatsInRow.Any())
                {
                    var selectedCouples = coupleSeatsInRow
                        .Where(g => !string.IsNullOrEmpty(g.MA_GHE) && selectedSet.Contains(g.MA_GHE.Trim().ToUpper()))
                        .OrderBy(g => g.SO_COT)
                        .ToList();

                    if (selectedCouples.Count % 2 != 0)
                    {
                        warningMessage = "Ghế đôi (Sweetbox) bắt buộc phải đặt theo cặp 2 ghế liền kề. Vui lòng chọn đủ cặp ghế đôi.";
                        return false;
                    }

                    // Đảm bảo mỗi cặp ghế đôi được chọn phải nằm sát nhau (cột lẻ đi với cột chẵn kế tiếp)
                    for (int idx = 0; idx < selectedCouples.Count; idx += 2)
                    {
                        var first = selectedCouples[idx];
                        var second = selectedCouples[idx + 1];
                        bool isAdjacentPair = (second.SO_COT == first.SO_COT + 1) && (first.SO_COT % 2 == 1) && !aisleAfterCols.Contains(first.SO_COT);
                        if (!isAdjacentPair)
                        {
                            string firstName = !string.IsNullOrEmpty(first.SOGHE) ? first.SOGHE.Trim() : (first.MA_GHE ?? "").Trim();
                            string secondName = !string.IsNullOrEmpty(second.SOGHE) ? second.SOGHE.Trim() : (second.MA_GHE ?? "").Trim();
                            warningMessage = $"Ghế đôi {firstName} và {secondName} không thuộc cùng một cặp Sweetbox liền kề. Vui lòng chọn đúng cặp ghế đôi cạnh nhau.";
                            return false;
                        }
                    }
                }
            }

            // 3. Kiểm tra quy tắc Ghế liền kề & Chống ghế mồ côi theo từng khối ghế (tách theo lối đi thực tế)
            foreach (var rowGroup in seatsByRow)
            {
                var rowSeats = rowGroup.OrderBy(g => g.SO_COT).ToList();
                bool userHasSeatInRow = rowSeats.Any(g => selectedSet.Contains(g.MA_GHE.Trim().ToUpper()));
                if (!userHasSeatInRow) continue;

                // 3a. Kiểm tra các ghế người dùng chọn trong cùng hàng phải liền kề nhau
                // (chỉ cho phép ngăn cách bởi ghế đã bán/đang bị người khác giữ, không cho bỏ trống ghế ở giữa)
                var selectedIndicesInRow = new List<int>();
                for (int i = 0; i < rowSeats.Count; i++)
                {
                    if (selectedSet.Contains(rowSeats[i].MA_GHE.Trim().ToUpper()))
                    {
                        selectedIndicesInRow.Add(i);
                    }
                }

                if (selectedIndicesInRow.Count >= 2)
                {
                    int minIdx = selectedIndicesInRow[0];
                    int maxIdx = selectedIndicesInRow[selectedIndicesInRow.Count - 1];
                    for (int i = minIdx + 1; i < maxIdx; i++)
                    {
                        string midCode = rowSeats[i].MA_GHE.Trim().ToUpper();
                        if (!selectedSet.Contains(midCode) && !soldOrHeldSet.Contains(midCode))
                        {
                            // Nếu có lối đi giữa 2 nhóm thì không báo lỗi nhảy cóc qua lối đi trừ khi để lại 1 ghế lẻ
                            bool crossedAisle = false;
                            for (int k = minIdx; k < maxIdx; k++)
                            {
                                if (aisleAfterCols.Contains(rowSeats[k].SO_COT)) { crossedAisle = true; break; }
                            }
                            if (!crossedAisle)
                            {
                                string tenGhe = !string.IsNullOrEmpty(rowSeats[i].SOGHE) ? rowSeats[i].SOGHE.Trim() : midCode;
                                warningMessage = $"Các ghế chọn trên cùng một hàng phải nằm liền kề cạnh nhau (đang bỏ trống ghế {tenGhe} ở giữa). Vui lòng chọn các ghế sát nhau.";
                                return false;
                            }
                        }
                    }
                }

                // 3b. Chia hàng thành các khối (blocks) ngăn cách bởi lối đi thực tế để kiểm tra ghế mồ côi
                var blocks = new List<List<GHE>>();
                var currentBlock = new List<GHE>();
                foreach (var seat in rowSeats)
                {
                    currentBlock.Add(seat);
                    if (aisleAfterCols.Contains(seat.SO_COT))
                    {
                        blocks.Add(currentBlock);
                        currentBlock = new List<GHE>();
                    }
                }
                if (currentBlock.Any()) blocks.Add(currentBlock);

                foreach (var block in blocks)
                {
                    int n = block.Count;
                    if (n <= 2) continue;

                    bool userInBlock = block.Any(g => selectedSet.Contains(g.MA_GHE.Trim().ToUpper()));
                    if (!userInBlock) continue;

                    bool[] isUser = new bool[n];
                    bool[] isOccupied = new bool[n];
                    for (int i = 0; i < n; i++)
                    {
                        string maGhe = block[i].MA_GHE.Trim().ToUpper();
                        isUser[i] = selectedSet.Contains(maGhe);
                        isOccupied[i] = isUser[i] || soldOrHeldSet.Contains(maGhe);
                    }

                    // Chỉ bắt lỗi ghế mồ côi đầu khối nếu CHÍNH NGƯỜI DÙNG chọn ghế sát cạnh nó (index 1)
                    if (!isOccupied[0] && isUser[1])
                    {
                        string tenGhe = !string.IsNullOrEmpty(block[0].SOGHE) ? block[0].SOGHE.Trim() : (block[0].MA_GHE ?? "").Trim();
                        warningMessage = $"Không thể để trống duy nhất 1 ghế sát rìa/lối đi ({tenGhe}). Vui lòng chọn thêm ghế {tenGhe} hoặc dịch vị trí sang cạnh đó.";
                        return false;
                    }

                    // Chỉ bắt lỗi ghế mồ côi cuối khối nếu CHÍNH NGƯỜI DÙNG chọn ghế sát cạnh nó (index n-2)
                    if (!isOccupied[n - 1] && isUser[n - 2])
                    {
                        string tenGhe = !string.IsNullOrEmpty(block[n - 1].SOGHE) ? block[n - 1].SOGHE.Trim() : (block[n - 1].MA_GHE ?? "").Trim();
                        warningMessage = $"Không thể để trống duy nhất 1 ghế sát rìa/lối đi ({tenGhe}). Vui lòng chọn thêm ghế {tenGhe} hoặc dịch vị trí sang cạnh đó.";
                        return false;
                    }

                    // Bắt lỗi ghế mồ côi kẹp giữa [Occupied] [Empty] [Occupied] khi ít nhất 1 bên do người dùng vừa chọn
                    for (int i = 1; i < n - 1; i++)
                    {
                        if (!isOccupied[i] && isOccupied[i - 1] && isOccupied[i + 1] && (isUser[i - 1] || isUser[i + 1]))
                        {
                            string tenGhe = !string.IsNullOrEmpty(block[i].SOGHE) ? block[i].SOGHE.Trim() : (block[i].MA_GHE ?? "").Trim();
                            warningMessage = $"Không thể để trống duy nhất 1 ghế lẻ ({tenGhe}) ở giữa. Vui lòng chọn ghế liền kề hoặc cách ít nhất 2 ghế trống.";
                            return false;
                        }
                    }
                }
            }

            return true;
        }
    }
}

