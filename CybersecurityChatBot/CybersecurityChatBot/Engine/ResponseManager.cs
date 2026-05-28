using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CyberSecurityChatBot.Engine
{

    

    namespace CyberSecurityChatBot.Engine
    {
        public class ResponseManager
        {
           
            private readonly Dictionary<string, List<string>> _responses = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            // PASSWORDS & AUTH
            {"password", new List<string> {
                "Use strong passwords: 12+ characters, mix of letters, numbers, symbols. Never reuse!",
                "Strong passwords are your first line of defense. Consider using a passphrase like 'PurpleTiger$RunsFast42!'",
                "Password tip: Use a password manager like Bitwarden or 1Password to generate and store unique passwords."
            }},
            {"2fa", new List<string> {
                "Two-Factor Authentication adds a second verification step (SMS, app, hardware key) beyond your password.",
                "Enable 2FA everywhere! Even if your password is stolen, attackers can't login without the second factor.",
                "Pro tip: Use an authenticator app instead of SMS for stronger 2FA protection."
            }},
            
            // PHISHING & SCAMS
            {"phishing", new List<string> {
                "Phishing tricks users into revealing sensitive info via fake emails, texts, or websites. Verify before clicking!",
                "Phishing defense: Check sender addresses carefully, hover over links to see real URLs, don't rush decisions.",
                "Legitimate organizations will NEVER ask for passwords via email. When in doubt, contact them officially."
            }},
            {"scam", new List<string> {
                "Scams trick victims into sending money or data. If it seems too good to be true, it is!",
                "Red flags: Urgent language, requests for gift cards, poor grammar, unexpected attachments. Pause and verify!",
                "Never share personal info with unsolicited callers. Hang up and call the official number from their website."
            }},
            
            // PRIVACY & DATA
            {"privacy", new List<string> {
                "Privacy = controlling your personal data. Review app permissions & privacy settings regularly.",
                "Limit personal details on social media. Cybercriminals use birthdays, pet names, etc. for password resets.",
                "Use privacy-focused browsers (Firefox, Brave) with tracking protection enabled for safer browsing."
            }},
            {"data breach", new List<string> {
                "Data breaches expose confidential info. Monitor accounts, use unique passwords, enable alerts.",
                "If a breach occurs, change passwords immediately, enable 2FA, and monitor for suspicious activity."
            }},

            // MALWARE & THREATS
            {"malware", new List<string> {
                "Malware = malicious software (viruses, ransomware, spyware). Keep systems updated & use antivirus!",
                "Avoid downloading software from untrusted sites. Always scan attachments before opening."
            }},
            {"ransomware", new List<string> {
                "Ransomware encrypts your files demanding payment. Backup regularly & never pay!",
                "Follow the 3-2-1 backup rule: 3 copies, 2 media types, 1 offsite location."
            }},

            // BROWSING & NETWORK
            {"https", new List<string> {
                "HTTPS encrypts web traffic. Always check for the padlock icon before entering sensitive info.",
                "Never enter passwords or personal data on HTTP sites. They transmit data in plain text."
            }},
            {"public wifi", new List<string> {
                "Public WiFi is risky. Use a VPN, avoid sensitive transactions, or use a mobile hotspot instead.",
                "Turn off file sharing and auto-connect when using public networks."

            }}

        };

            public string GetRandomResponse(string topic)
            {
                if (_responses.ContainsKey(topic) && _responses[topic].Count > 0)
                {
                    // Returns a random tip from the list
                    return _responses[topic][new Random().Next(_responses[topic].Count)];
                }
                // Fallback for topics not in the dictionary
                return "I'm still learning about that! Try asking about passwords, phishing, privacy, malware, or safe browsing.";
            }

            public bool HasTopic(string keyword) => _responses.ContainsKey(keyword);
        }
    }
}

         