using CyberSecurityChatBot.Engine.CyberSecurityChatBot.Engine;
using System;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CyberSecurityChatBot.Engine
{
    //  Formats tone based on sentiment
    public delegate string ToneFormatter(string baseMessage, string sentiment);

    public class ChatBotEngine
    {
        public Memory UserMemory { get; } = new Memory();
        public SentimentDetector Sentiment { get; } = new SentimentDetector();

        private readonly ResponseManager _responses;
        private string _currentTopic = null;
        private bool _awaitingFollowUp = false; 

        public ToneFormatter FormatTone { get; set; }

        public ChatBotEngine()
        {
            _responses = new ResponseManager();

            
            FormatTone = (msg, sentiment) => sentiment switch
            {
                "worried" => $"I understand it can feel overwhelming. {msg}",
                "frustrated" => $"I hear you. Cybersecurity can be tricky, but I'm here to help. {msg}",
                "curious" => $"That's great curiosity to have! {msg}",
                _ => msg
            };
        }

        public string ProcessInput(string userInput)
        {
            userInput = userInput.Trim();
            if (string.IsNullOrEmpty(userInput))
                return "Please enter a message.";

            UserMemory.AddToHistory($"User: {userInput}");

            //  STEP 1: Ask for name if not yet stored
            if (string.IsNullOrEmpty(UserMemory.UserName))
            {
                UserMemory.UserName = userInput;
                UserMemory.AddTopicWithDefinition("introduction", $"User introduced themselves as {userInput}");
                return $"Nice to meet you, {userInput}! 🛡️\nWhat cybersecurity topic would you like to explore? (e.g., password, phishing, privacy, scam)";
            }

            //  STEP 2: Handle "Ask for More" Flow
            if (_awaitingFollowUp)
            {
                string lower = userInput.ToLower();

                // User wants MORE on current topic
                if (lower.Contains("yes") || lower.Contains("more") || lower.Contains("continue") ||
                    lower.Contains("tell me") || lower.Contains("another") || lower.Contains("explain") || lower.Contains("tip"))
                {
                    _awaitingFollowUp = false;
                    string tip = _responses.GetRandomResponse(_currentTopic);
                    UserMemory.AddToHistory($"Bot: More tips on {_currentTopic}");

                    return FormatTone($"{tip}\n\nWould you like to know more about {_currentTopic}, or ask about a different topic?",
                                     Sentiment.Detect(userInput));
                }
                // User wants to STOP or change topic
                else if (lower.Contains("no") || lower.Contains("stop") || lower.Contains("different") ||
                         lower.Contains("new topic") || lower.Contains("keep it") || lower.Contains("that's enough"))
                {
                    _awaitingFollowUp = false;
                    _currentTopic = null;
                    return "Got it. What else would you like to know about?";
                }
                
                _awaitingFollowUp = false;
            }

            //  STEP 3: Keyword Recognition & Dictionary Routing
            string topic = DetectTopic(userInput);
            if (topic != null)
            {
                _currentTopic = topic;
                string definition = _responses.GetRandomResponse(topic);

                // Store topic + definition in memory
                UserMemory.AddTopicWithDefinition(topic, definition);

                // Set state to await follow-up
                _awaitingFollowUp = true;

                return FormatTone($"{definition}\n\nWould you like to know more about {topic}, or explore a different cybersecurity topic?",
                                 Sentiment.Detect(userInput));
            }

            //  STEP 4: Memory Recall Command
            if (userInput.ToLower().Contains("memory") || userInput.ToLower().Contains("recall") ||
                userInput.ToLower().Contains("previous topics") || userInput.ToLower().Contains("what do you remember"))
            {
                return $"Hi {UserMemory.UserName}, here's what we've covered so far:\n{UserMemory.GetDetailedRecall()}";
            }

            // STEP 5: Default Fallback (Input Validation)
            return "I didn't quite understand that. Could you rephrase or ask about password safety, phishing, privacy, scams, or malware?";
        }

        private string DetectTopic(string input)
        {
            input = input.ToLower();
            if (input.Contains("password") || input.Contains("passcode") || input.Contains("2fa") || input.Contains("mfa"))
                return "password";
            if (input.Contains("phish") || input.Contains("scam") || input.Contains("fraud") || input.Contains("fake email"))
                return "phishing";
            if (input.Contains("privacy") || input.Contains("data") || input.Contains("tracking") || input.Contains("personal info"))
                return "privacy";
            if (input.Contains("malware") || input.Contains("virus") || input.Contains("ransomware") || input.Contains("trojan"))
                return "malware";
            if (input.Contains("browse") || input.Contains("link") || input.Contains("safe") || input.Contains("https") || input.Contains("wifi"))
                return "https";
            return null;
        }
    }
}