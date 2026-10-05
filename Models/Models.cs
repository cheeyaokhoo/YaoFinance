using System.Text.Json.Serialization;

namespace Iris_project.Models
{
    // 核心请求体：包含聊天历史
    public class ChatCompletionRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<Message> Messages { get; set; } = new();

        [JsonPropertyName("stream")]
        public bool Stream { get; set; } = false; // 非流式请求
    }

    // 消息单元
    public class Message
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty; // system, user, assistant

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    // 核心响应体：API 返回的整个 JSON
    public class ChatCompletionResponse
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("choices")]
        public List<Choice> Choices { get; set; } = new();
    }

    // AI 生成的回答选项
    public class Choice
    {
        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("message")]
        public Message Message { get; set; } = new();

        [JsonPropertyName("finish_reason")]
        public string FinishReason { get; set; } = string.Empty;
    }
}