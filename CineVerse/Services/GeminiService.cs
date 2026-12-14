using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Configuration;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace DoAn_QuanLyVeXemPhimTrucTiep.Services
{
    public class GeminiService
    {
        private static readonly HttpClient HttpClient = new HttpClient();

        public async Task<string> AskAsync(string question, string cinemaContext)
        {
            string apiKey = ConfigurationManager.AppSettings["GeminiApiKey"];
            string model = ConfigurationManager.AppSettings["GeminiModel"];

            if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_GEMINI_API_KEY")
            {
                throw new InvalidOperationException("GeminiApiKey chưa được cấu hình.");
            }

            if (string.IsNullOrWhiteSpace(model))
            {
                model = "gemini-3.1-flash-lite";
            }

            string prompt =
                "Bạn là trợ lý tư vấn của rạp phim CineVerse.\n" +
                "Chỉ trả lời dựa trên thông tin CineVerse được cung cấp bên dưới.\n" +
                "Nếu không có thông tin phù hợp, hãy nói rõ là CineVerse chưa có dữ liệu này.\n" +
                "Không được tự bịa giá vé, lịch chiếu, phòng chiếu hoặc thông tin phim.\n" +
                "Trả lời bằng tiếng Việt, ngắn gọn, thân thiện.\n\n" +
                "THÔNG TIN CINEVERSE:\n" + cinemaContext +
                "\n\nCÂU HỎI CỦA KHÁCH:\n" + question;

            var body = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.3,
                    maxOutputTokens = 500
                }
            };

            string url = "https://generativelanguage.googleapis.com/v1beta/models/"
                + Uri.EscapeDataString(model)
                + ":generateContent?key="
                + Uri.EscapeDataString(apiKey);

            using (var content = new StringContent(
                JsonConvert.SerializeObject(body),
                Encoding.UTF8,
                "application/json"))
            using (HttpResponseMessage response = await HttpClient.PostAsync(url, content))
            {
                string responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException("Gemini API trả về lỗi: " + response.StatusCode);
                }

                JObject json = JObject.Parse(responseBody);
                string answer = (string)json["candidates"]?[0]?["content"]?["parts"]?[0]?["text"];

                if (string.IsNullOrWhiteSpace(answer))
                {
                    throw new InvalidOperationException("Gemini không trả về nội dung.");
                }

                return answer.Trim();
            }
        }

        public static string BuildCinemaContext<TMovie, TSchedule>(
            System.Collections.Generic.IEnumerable<TMovie> movies,
            System.Collections.Generic.IEnumerable<TSchedule> schedules)
        {
            var movieLines = movies.Select(movie => JsonConvert.SerializeObject(movie));
            var scheduleLines = schedules.Select(schedule => JsonConvert.SerializeObject(schedule));

            return "Thông tin chung: CineVerse là rạp chiếu phim tại TP. Hồ Chí Minh. " +
                   "Khách hàng có thể xem phim, xem lịch chiếu và đặt vé trên website.\n" +
                   "Danh sách phim:\n" + string.Join("\n", movieLines) +
                   "\nLịch chiếu:\n" + string.Join("\n", scheduleLines);
        }
    }
}
