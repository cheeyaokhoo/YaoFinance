using Iris_project.Models;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text;

namespace Iris_project.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ChatController : ControllerBase
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _model;

        public ChatController(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;

            var settings = configuration.GetSection("DeepSeekApiSettings");
            _apiKey = settings["ApiKey"] ?? "";
            _model = settings["Model"] ?? "deepseek-chat";

            // 设置 HttpClient 基础配置
            _httpClient.BaseAddress = new Uri(settings["BaseUrl"] ?? "https://api.deepseek.com/v1/");
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        [HttpPost("send")]
        public async Task<IActionResult> SendMessage([FromBody] List<Message> chatHistory)
        {
            if (chatHistory == null || !chatHistory.Any())
            {
                return BadRequest("聊天历史不能为空");
            }

            try
            {
                // 1. 构建请求对象
                var requestBody = new ChatCompletionRequest
                {
                    Model = _model,
                    Messages = chatHistory
                };

                var jsonContent = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                // 2. 发送请求给 DeepSeek
                var response = await _httpClient.PostAsync("chat/completions", content);

                if (response.IsSuccessStatusCode)
                {
                    // 3. 解析成功的响应
                    var responseStream = await response.Content.ReadAsStreamAsync();
                    var apiResponse = await JsonSerializer.DeserializeAsync<ChatCompletionResponse>(responseStream);

                    var assistantMessage = apiResponse?.Choices?.FirstOrDefault()?.Message;
                    if (assistantMessage != null)
                    {
                        return Ok(assistantMessage);
                    }
                    return StatusCode(500, "API 返回了空回答");
                }
                else
                {
                    // 处理错误
                    var errorDetails = await response.Content.ReadAsStringAsync();
                    return StatusCode((int)response.StatusCode, $"API 错误: {errorDetails}");
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"服务器内部错误: {ex.Message}");
            }
        }
    }
}