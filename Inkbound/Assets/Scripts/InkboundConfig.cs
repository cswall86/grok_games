using UnityEngine;

namespace Inkbound
{
    [CreateAssetMenu(fileName = "InkboundConfig", menuName = "Inkbound/Config")]
    public class InkboundConfig : ScriptableObject
    {
        [Tooltip("Full URL of the Inkbound proxy. Example: https://your-site.netlify.app/.netlify/functions/chat. The Anthropic API key stays on that server.")]
        public string proxyUrl = "";
    }
}
