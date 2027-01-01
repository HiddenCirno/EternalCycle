using SPTarkov.Server.Core.Models.Utils;
using System.Text.Json.Serialization;

namespace EternalCycleServer
{
    public class SyncResourceRequest : IRequestData
    {
        [JsonPropertyName("clientHashes")]
        public Dictionary<string, string> ClientHashes { get; set; } = new Dictionary<string, string>();
    }

    public class SyncResourceResponse
    {
        [JsonPropertyName("validFiles")]
        public List<string> ValidFiles { get; set; } = new List<string>();

        [JsonPropertyName("filesToUpdate")]
        public Dictionary<string, string> FilesToUpdate { get; set; } = new Dictionary<string, string>();
    }
    public class VoiceResourceRequest
    {
        [JsonPropertyName("VoicePath")]
        public Dictionary<string, string> VoicePath { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>
    /// 永恒时序专用：返回数据库中 customization_seller=true 的自定义商人 ID。
    /// 走本模组启动时注册的 /eternalcycle/* 私有路由，不经过 /singleplayer/moddedTraders，
    /// 避免与其他模组（如 VisitAPI）争抢该公共路由。
    /// </summary>
    public class CustomizationTradersResponse
    {
        [JsonPropertyName("ModdedTraders")]
        public List<string> ModdedTraders { get; set; } = new List<string>();
    }
}