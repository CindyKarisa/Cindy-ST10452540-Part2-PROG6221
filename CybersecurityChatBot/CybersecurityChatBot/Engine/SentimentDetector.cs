using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CyberSecurityChatBot.Engine
{
    

namespace CyberSecurityChatBot.Engine
    {
        public class SentimentDetector
        {
            public string Detect(string input)
            {
                string lower = input.ToLower();

                if (new[] { "worried", "scared", "anxious", "afraid", "unsafe", "concerned" }
                    .Any(w => lower.Contains(w)))
                    return "worried";

                if (new[] { "frustrated", "annoyed", "confusing", "hard", "stupid", "hate" }
                    .Any(w => lower.Contains(w)))
                    return "frustrated";

                if (new[] { "curious", "wonder", "how", "why", "interesting", "learn", "teach me" }
                    .Any(w => lower.Contains(w)))
                    return "curious";

                return "neutral";
            }
        }
    }
}

