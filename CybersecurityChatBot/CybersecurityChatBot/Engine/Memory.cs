using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.Collections.Generic;
using System.Linq;

namespace CyberSecurityChatBot.Engine 
{
    public class Memory 
    {
        public string UserName { get; set; } = "";
        public string FavoriteTopic { get; set; } = "";

        private List<string> _chatHistory = new List<string>();
        private Dictionary<string, string> _topicsAndDefinitions = new Dictionary<string, string>();

        public void AddToHistory(string message) => _chatHistory.Add(message);

        public void AddTopicWithDefinition(string topic, string definition)
        {
            string key = topic.ToLower();
            if (!_topicsAndDefinitions.ContainsKey(key))
            {
                _topicsAndDefinitions[key] = definition;
            }
        }

        public string GetTopicsSummary() =>
            _topicsAndDefinitions.Count == 0 ? "nothing yet" : string.Join(", ", _topicsAndDefinitions.Keys);

        public string GetDetailedRecall() =>
            _topicsAndDefinitions.Count == 0 ? "I haven't covered any topics yet."
            : string.Join("\n", _topicsAndDefinitions.Select(kvp => $"• {kvp.Key}: {kvp.Value}"));
    }
}

