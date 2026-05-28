using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CyborgChatbot
{
    public partial class MainWindow : Window
    {
        // ── Speech ──────────────────────────────────────────────────────────
        private SpeechSynthesizer? _speaker;

        //  User memory 
        private string _userName = "";
        private string _userInterest = "";       // remembered favourite topic
        private string _userMood = "";           //  detected sentiment
        private string _lastTopic = "";          // for follow-up ("tell me more")

        //  Response banks 
        private readonly Dictionary<string, string> _responses;
        private readonly Dictionary<string, List<string>> _randomResponses;
        private readonly Dictionary<string, string> _sentimentResponses;

        //  Sentiment keyword lists 
        private readonly List<string> _worriedWords = new() { "worried", "scared", "afraid", "anxious", "nervous", "fear", "concern", "unsafe" };
        private readonly List<string> _frustratedWords = new() { "frustrated", "annoyed", "angry", "confused", "lost", "stuck", "useless", "hate" };
        private readonly List<string> _curiousWords = new() { "curious", "interested", "want to know", "tell me", "learn", "how does", "what is", "explain" };
        private readonly List<string> _happyWords = new() { "great", "awesome", "amazing", "love", "excellent", "fantastic", "good", "nice", "thanks", "thank you" };

        //  Quick-topic sidebar buttons 
        private readonly List<string> _quickTopics = new()
        {
            "password", "phishing", "malware",
            "2fa", "encryption", "vpn",
            "ransomware", "privacy", "firewall",
            "backup"
        };

        //  Follow-up phrases 
        private readonly List<string> _followUpPhrases = new()
        { "tell me more", "more", "explain more", "give me another tip",
          "another tip", "go on", "continue", "elaborate", "expand" };

        //  Colour brushes 
        private readonly SolidColorBrush _botNameColor = new(Color.FromRgb(0, 229, 255));   // cyan
        private readonly SolidColorBrush _userNameColor = new(Color.FromRgb(255, 0, 170));   // magenta
        private readonly SolidColorBrush _botBubble = new(Color.FromRgb(17, 34, 68));
        private readonly SolidColorBrush _userBubble = new(Color.FromRgb(26, 10, 46));
        private readonly SolidColorBrush _sentimentColor = new(Color.FromRgb(255, 200, 0));   // gold
        private readonly SolidColorBrush _systemColor = new(Color.FromRgb(0, 255, 136));   // green
        private readonly SolidColorBrush _textColor = new(Color.FromRgb(232, 234, 246));

        public MainWindow()
        {
            InitializeComponent();
            _responses = BuildResponses();
            _randomResponses = BuildRandomResponses();
            _sentimentResponses = BuildSentimentResponses();

            TopicButtons.ItemsSource = _quickTopics;

            InitializeSpeech();
            Loaded += MainWindow_Loaded;
        }

        // ════════════════════════════════════════════════════════════════════
        //  INITIALISATION
        // ════════════════════════════════════════════════════════════════════

        private void InitializeSpeech()
        {
            try
            {
                _speaker = new SpeechSynthesizer { Volume = 100, Rate = 0 };
            }
            catch { /* speech unavailable */ }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            NameInputBox.Focus();
        }

        // ════════════════════════════════════════════════════════════════════
        //  NAME ENTRY OVERLAY
        // ════════════════════════════════════════════════════════════════════

        private void NameInputBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return) SubmitName();
        }

        private void NameSubmit_Click(object sender, RoutedEventArgs e) => SubmitName();

        private void SubmitName()
        {
            string name = NameInputBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name)) { NameInputBox.BorderBrush = Brushes.Red; return; }

            _userName = name;
            NameOverlay.Visibility = Visibility.Collapsed;
            UserInputBox.IsEnabled = true;
            SendBtn.IsEnabled = true;
            UserInputBox.Focus();

            // Update memory
            UpdateMemoryPanel();
            SetStatus($"Chatting with {_userName}");

            // Voice greeting
            SpeakAsync($"Hello {_userName}! Welcome to the Cybersecurity Awareness Bot. I'm Cyborg, here to help you stay safe online.");

            // Welcome messages
            AddBotMessage($"Hello, {_userName}! I'm Cyborg, your cybersecurity awareness assistant.");
            AddBotMessage("I can help you with topics like passwords, phishing, malware, encryption, VPNs, and much more.");
            AddBotMessage("Try the quick-topic buttons on the left, or just type a question below!");
        }

        // send message
        private void UserInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return) ProcessInput();
        }

        private void SendButton_Click(object sender, RoutedEventArgs e) => ProcessInput();

        private void ProcessInput()
        {
            string input = UserInputBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            UserInputBox.Clear();
            AddUserMessage(input);
            SetStatus("Cyborg is thinking...");

            _ = Task.Delay(400).ContinueWith(_ =>
            {
                Dispatcher.Invoke(() =>
                {
                    // GenerateResponse returns the text AND sets _lastTopic if a keyword matched
                    string topicBefore = _lastTopic;
                    string response = GenerateResponse(input);

                    // Show "Want to know more?" only when a new keyword topic was matched
                    bool topicWasMatched = _lastTopic != topicBefore || !string.IsNullOrEmpty(_lastTopic);
                    bool isSimpleReply = response.StartsWith("Goodbye") ||
                                        response.StartsWith("I didn't") ||
                                        response.StartsWith("I'd love") ||
                                        response.StartsWith("Glad to") ||
                                        response.StartsWith("I hear you");

                    AddBotMessage(response, showMoreButton: topicWasMatched && !isSimpleReply);
                    SetStatus($"Chatting with {_userName}");
                });
            });
        }

        // ════════════════════════════════════════════════════════════════════
        //  RESPONSE GENERATION
        // ════════════════════════════════════════════════════════════════════

        private string GenerateResponse(string input)
        {
            string lower = input.ToLower();

            // 1. EXIT
            if (lower == "exit" || lower == "bye" || lower == "goodbye")
                return $"Goodbye, {_userName}! Stay vigilant online.";

            // 2. SENTIMENT DETECTION — respond empathetically first
            string? sentimentResponse = DetectSentiment(lower);
            if (sentimentResponse != null)
                return sentimentResponse;

            // 3. MEMORY — interest registration
            
            var interestMatch = TryExtractInterest(lower);
            if (interestMatch != null)
            {
                _userInterest = interestMatch;
                UpdateMemoryPanel();
                return $"Got it! I'll remember that you're interested in **{interestMatch}**. " +
                       $"It's a crucial part of staying safe online.\n\n" +
                       $"{GetResponseForTopic(interestMatch)}";
            }

            // 4. FOLLOW-UP — "tell me more", "another tip"
            if (_followUpPhrases.Any(f => lower.Contains(f)))
            {
                if (!string.IsNullOrEmpty(_lastTopic))
                    return $"Sure! Here's more on **{_lastTopic}**:\n\n{GetRandomTip(_lastTopic)}";
                return "I'd love to elaborate! Could you remind me which topic you'd like more on?";
            }

            // 5. RANDOM RESPONSE BANK (multi-response topics)
            foreach (var kvp in _randomResponses)
            {
                if (ContainsKeyword(lower, kvp.Key))
                {
                    _lastTopic = kvp.Key;
                    var list = kvp.Value;
                    return list[new Random().Next(list.Count)];
                }
            }

            // 6. MAIN KEYWORD DICTIONARY
            foreach (var kvp in _responses)
            {
                if (ContainsKeyword(lower, kvp.Key))
                {
                    _lastTopic = kvp.Key;
                    // Personalise if we know their interest
                    string extra = (!string.IsNullOrEmpty(_userInterest) && kvp.Key.Contains(_userInterest))
                        ? $"\n\n💾 As someone interested in **{_userInterest}**, this is especially relevant for you!"
                        : "";
                    return kvp.Value + extra;
                }
            }

            // 7. DEFAULT
            return $"Hmm, I didn't quite catch that, {_userName}. Try asking about: passwords, phishing, malware, 2fa, vpn, ransomware, or type 'help' for all topics.";
        }

        // ════════════════════════════════════════════════════════════════════
        //  SENTIMENT DETECTION
        // ════════════════════════════════════════════════════════════════════

        private string? DetectSentiment(string lower)
        {
            // Worried / scared
            if (_worriedWords.Any(w => lower.Contains(w)))
            {
                _userMood = "worried";
                UpdateMemoryPanel();
                string topic = ExtractTopicFromSentiment(lower);
                string tip = string.IsNullOrEmpty(topic) ? "" : $"\n\n{GetResponseForTopic(topic)}";
                return $"It's completely understandable to feel that way, {_userName}. " +
                       $"Cyber threats can feel overwhelming, but knowledge is your best defense. " +
                       $"You're already doing the right thing by learning!{tip}";
            }

            // Frustrated
            if (_frustratedWords.Any(w => lower.Contains(w)))
            {
                _userMood = "frustrated";
                UpdateMemoryPanel();
                return $"I hear you, {_userName} — cybersecurity can feel complex. " +
                       $"Let's take it one step at a time. " +
                       $"What specific topic is giving you trouble? I'll explain it simply.";
            }

            // Curious
            if (_curiousWords.Any(w => lower.Contains(w)) && lower.Length < 30)
            {
                _userMood = "curious";
                UpdateMemoryPanel();
                // Don't override — let normal keyword matching handle it
                return null;
            }

            // Happy / positive
            if (_happyWords.Any(w => lower.Contains(w)))
            {
                _userMood = "positive";
                UpdateMemoryPanel();
                return $"Glad to hear that, {_userName}! Staying positive about cybersecurity is a great attitude. " +
                       $"Keep asking questions — what else can I help you with?";
            }

            return null;
        }

       
        private string ExtractTopicFromSentiment(string lower)
        {
            foreach (var key in _responses.Keys)
                if (lower.Contains(key)) return key;
            return "";
        }

        // ════════════════════════════════════════════════════════════════════
        //  MEMORY / INTEREST EXTRACTION
        // ════════════════════════════════════════════════════════════════════

        private string? TryExtractInterest(string lower)
        {
            var triggers = new[] { "interested in", "i like", "i love", "favourite topic is", "my interest is", "i care about" };
            foreach (var t in triggers)
            {
                int idx = lower.IndexOf(t);
                if (idx >= 0)
                {
                    string after = lower.Substring(idx + t.Length).Trim();
                    // Try to match a known keyword
                    foreach (var key in _responses.Keys)
                        if (after.Contains(key)) return key;
                    // Otherwise return first word
                    string firstWord = after.Split(' ')[0].Trim('.', ',', '!', '?');
                    if (!string.IsNullOrEmpty(firstWord)) return firstWord;
                }
            }
            return null;
        }

        private string GetResponseForTopic(string topic)
        {
            foreach (var kvp in _responses)
                if (kvp.Key.Contains(topic) || topic.Contains(kvp.Key))
                    return kvp.Value;
            return "I don't have specific info on that yet, but keep asking!";
        }

        private string GetRandomTip(string topic)
        {
            // Direct match first
            if (_randomResponses.TryGetValue(topic, out var list))
                return list[new Random().Next(list.Count)];

            //  find a key that contains or is contained by the topic
            foreach (var kvp in _randomResponses)
                if (kvp.Key.Contains(topic) || topic.Contains(kvp.Key))
                    return kvp.Value[new Random().Next(kvp.Value.Count)];

            // Fallback to main dictionary description
            return GetResponseForTopic(topic);
        }

                //  KEYWORD MATCHING  
        

        private static bool ContainsKeyword(string input, string keyword)
        {
            char[] sep = { ' ', '.', ',', '!', '?', ';', ':', '"', '\'', '(', ')', '[', ']', '{', '}', '-', '_' };
            var inputWords = input.ToLower().Split(sep, StringSplitOptions.RemoveEmptyEntries);
            var keywordWords = keyword.ToLower().Split(' ');

            if (keywordWords.Length == 1)
                return inputWords.Contains(keywordWords[0]);

            for (int i = 0; i <= inputWords.Length - keywordWords.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < keywordWords.Length; j++)
                {
                    if (inputWords[i + j] != keywordWords[j]) { match = false; break; }
                }
                if (match) return true;
            }
            return false;
        }

        
        //  UI HELPERS
        

        
        private void AddBotMessage(string text, bool showMoreButton = false)
        {
            var bubble = CreateBubble("Cyborg", text, _botNameColor, _botBubble, HorizontalAlignment.Left);
            ChatPanel.Children.Add(bubble);
            AnimateBubble(bubble);

            // Only show the button if there is a known topic to expand on
            if (showMoreButton && !string.IsNullOrEmpty(_lastTopic))
                AddMoreButton(_lastTopic);

            ScrollToBottom();
            SpeakAsync(StripMarkdown(text));
        }

        
        
        private void AddMoreButton(string topic)
        {
            // Build the button
            var btn = new Button
            {
                Content = "Want to know more about " + topic + "?",
                Margin = new Thickness(0, 4, 0, 0),
                Padding = new Thickness(14, 7, 14, 7),
                Background = new SolidColorBrush(Color.FromRgb(10, 30, 60)),
                Foreground = new SolidColorBrush(Color.FromRgb(0, 229, 255)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                BorderBrush = new SolidColorBrush(Color.FromRgb(0, 229, 255)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left
            };


            btn.Template = CreateMoreButtonTemplate();

            // Click show full deep dive
            btn.Click += (s, e) =>
            {
                ChatPanel.Children.Remove(btn);
                string deepDive = BuildDeepDive(topic);
                AddBotMessage(deepDive, showMoreButton: false);
            };

            ChatPanel.Children.Add(btn);
            AnimateBubble(btn);
        }


        private static ControlTemplate CreateMoreButtonTemplate()
        {
            var template = new ControlTemplate(typeof(Button));

            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "border";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            borderFactory.SetValue(Border.PaddingProperty, new Thickness(14, 7, 14, 7));
            borderFactory.SetBinding(Border.BackgroundProperty,
                new System.Windows.Data.Binding("Background")
                { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderBrushProperty,
                new System.Windows.Data.Binding("BorderBrush")
                { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderThicknessProperty,
                new System.Windows.Data.Binding("BorderThickness")
                { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;

            // Hover trigger — brighten background
            var trigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            trigger.Setters.Add(new Setter(Border.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(0, 60, 100)), "border"));
            template.Triggers.Add(trigger);

            return template;
        }


        private void AddUserMessage(string text)
        {
            var bubble = CreateBubble(_userName, text, _userNameColor, _userBubble, HorizontalAlignment.Right);
            ChatPanel.Children.Add(bubble);
            AnimateBubble(bubble);
            ScrollToBottom();
        }

        private Border CreateBubble(string label, string text, SolidColorBrush nameColor,
                                    SolidColorBrush bgColor, HorizontalAlignment alignment)
        {
            // Parse
            var tb = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                Foreground = _textColor,
                LineHeight = 20
            };
            ApplyBoldMarkdown(tb, text);

            var border = new Border
            {
                Background = bgColor,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 6, 0, 0),
                MaxWidth = 560,
                HorizontalAlignment = alignment,
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text       = label,
                            Foreground = nameColor,
                            FontFamily = new FontFamily("Consolas"),
                            FontSize   = 10,
                            FontWeight = FontWeights.Bold,
                            Margin     = new Thickness(0, 0, 0, 4)
                        },
                        tb
                    }
                }
            };

            // Cyan left border for bot messages
            if (alignment == HorizontalAlignment.Left)
                border.BorderBrush = new SolidColorBrush(Color.FromArgb(80, 0, 229, 255));

            border.BorderThickness = alignment == HorizontalAlignment.Left
                ? new Thickness(3, 0, 0, 0)
                : new Thickness(0, 0, 3, 0);

            return border;
        }


        private static void ApplyBoldMarkdown(TextBlock tb, string text)
        {
            int i = 0;
            while (i < text.Length)
            {
                int bold = text.IndexOf("**", i);
                if (bold < 0) { tb.Inlines.Add(new Run(text.Substring(i))); break; }

                if (bold > i) tb.Inlines.Add(new Run(text.Substring(i, bold - i)));

                int end = text.IndexOf("**", bold + 2);
                if (end < 0) { tb.Inlines.Add(new Run(text.Substring(bold))); break; }

                tb.Inlines.Add(new Bold(new Run(text.Substring(bold + 2, end - bold - 2)))
                {
                    Foreground = new SolidColorBrush(Color.FromRgb(0, 229, 255))
                });
                i = end + 2;
            }
        }

        private static string StripMarkdown(string text) => text.Replace("**", "");

        private static void AnimateBubble(UIElement element)
        {
            element.Opacity = 0;
            var anim = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(250)));
            element.BeginAnimation(OpacityProperty, anim);
        }

        private void ScrollToBottom()
        {
            ChatScrollViewer.ScrollToEnd();
        }

        private void SetStatus(string text) => StatusLabel.Text = text;

        private void UpdateMemoryPanel()
        {
            MemoryNameLabel.Text = $"Name: {(_userName != "" ? _userName : "—")}";
            MemoryTopicLabel.Text = $"Interest: {(_userInterest != "" ? _userInterest : "—")}";
            MemoryMoodLabel.Text = $"Mood: {(_userMood != "" ? _userMood : "—")}";
        }

        // side-bar quick topics


        private void TopicButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn)
            {
                string topic = btn.Content.ToString()?.Trim() ?? "";
                UserInputBox.Text = topic;
                ProcessInput();
            }
        }


        //  CLEAR CHAT


        private void ClearChat_Click(object sender, RoutedEventArgs e)
        {
            ChatPanel.Children.Clear();
            AddBotMessage($"Chat cleared! How can I help you next, {_userName}?");
        }

       
        //  SPEECH
        

        private void SpeakAsync(string text)
        {
            if (_speaker == null) return;
            try
            {
                _speaker.SpeakAsyncCancelAll();
                _speaker.SpeakAsync(text);
            }
            catch { /* ignore */ }
        }

        protected override void OnClosed(EventArgs e)
        {
            _speaker?.Dispose();
            base.OnClosed(e);
        }

       
        //  DEEP DIVE — full types, examples, and tips per topic
       

        
        private static string BuildDeepDive(string topic) =>
            topic.ToLower() switch
            {
                "password" or "passwords" =>
                    "**Types of Password Attacks:**\n" +
                    "- Brute Force: tries every possible combination until it finds yours.\n" +
                    "- Dictionary Attack: tries common words and known passwords.\n" +
                    "- Credential Stuffing: uses leaked username/password pairs from other breaches.\n\n" +
                    "**Real Example:**\n" +
                    "In 2023, a credential stuffing attack hit a South African streaming service. Users who reused their email and password from a previous breach lost immediate access to their accounts.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Use 12 or more characters combining upper, lower, numbers, and symbols.\n" +
                    "- Never reuse a password across different sites.\n" +
                    "- Use a password manager like Bitwarden to generate and store unique passwords.\n" +
                    "- Change passwords immediately after any known breach.",

                "phishing" =>
                    "**Types of Phishing:**\n" +
                    "- Email Phishing: mass fake emails pretending to be trusted brands.\n" +
                    "- Spear Phishing: personalised attack targeting a specific person.\n" +
                    "- Smishing: phishing via SMS text message.\n" +
                    "- Vishing: phishing over a voice call.\n" +
                    "- Clone Phishing: a copy of a legitimate email with a malicious link swapped in.\n\n" +
                    "**Real Example:**\n" +
                    "Thousands of South Africans received fake SARS refund emails during tax season. The emails linked to a convincing copy of the SARS eFiling site that harvested login credentials and banking details.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Hover over links before clicking to check the real URL.\n" +
                    "- Check the sender email address carefully, not just the display name.\n" +
                    "- SARS, banks, and government bodies never ask for passwords via email.\n" +
                    "- When in doubt, go directly to the official website by typing the address yourself.",

                "malware" =>
                    "**Types of Malware:**\n" +
                    "- Virus: attaches to files and spreads when executed.\n" +
                    "- Ransomware: encrypts your files and demands payment.\n" +
                    "- Spyware: secretly monitors your activity.\n" +
                    "- Trojan: disguises itself as legitimate software.\n" +
                    "- Worm: self-replicates across networks without user action.\n" +
                    "- Adware: shows unwanted ads and tracks your behaviour.\n" +
                    "- Rootkit: hides deep in the system to maintain attacker access.\n\n" +
                    "**Real Example:**\n" +
                    "In 2021, a South African logistics company was infected with malware through a phishing email attachment. The malware spread across the internal network, encrypting servers and causing weeks of operational downtime.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Keep your operating system and all software updated at all times.\n" +
                    "- Use a reputable antivirus such as Windows Defender or Malwarebytes.\n" +
                    "- Never download software from unofficial or pirated sources.\n" +
                    "- Do not plug in unknown USB drives.",

                "ransomware" =>
                    "**Types of Ransomware:**\n" +
                    "- Crypto Ransomware: encrypts files and demands payment for the decryption key.\n" +
                    "- Locker Ransomware: locks you out of the entire device without encrypting files.\n" +
                    "- Double Extortion: encrypts files AND threatens to leak stolen data publicly.\n" +
                    "- Ransomware-as-a-Service (RaaS): criminals rent ransomware tools to other attackers.\n\n" +
                    "**Real Example:**\n" +
                    "Transnet, South Africa's state-owned port operator, suffered a ransomware attack in July 2021 that forced them to declare force majeure at major ports. Container operations were disrupted for days, affecting the country's entire supply chain.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Follow the 3-2-1 backup rule: 3 copies, 2 media types, 1 stored offline.\n" +
                    "- Never pay the ransom — it funds more attacks and does not guarantee recovery.\n" +
                    "- Isolate any infected device from your network immediately.\n" +
                    "- Keep all software patched; most ransomware exploits known vulnerabilities.",

                "virus" =>
                    "**Types of Computer Viruses:**\n" +
                    "- File Infector: attaches to executable files (.exe) and spreads when run.\n" +
                    "- Boot Sector Virus: infects the master boot record, loading before the OS.\n" +
                    "- Macro Virus: hides inside Office documents and activates when macros run.\n" +
                    "- Polymorphic Virus: changes its own code to evade antivirus detection.\n\n" +
                    "**Real Example:**\n" +
                    "The ILOVEYOU virus (2000) spread via email as a fake love letter attachment. It overwrote personal files and sent itself to every contact in Outlook, infecting over 50 million computers and causing an estimated 10 billion dollars in damage within 10 days.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Never open email attachments from unknown senders.\n" +
                    "- Disable automatic macro execution in Microsoft Office.\n" +
                    "- Run real-time antivirus protection and keep its definitions updated.\n" +
                    "- Only download software from official, verified sources.",

                "spyware" =>
                    "**Types of Spyware:**\n" +
                    "- Adware Spyware: tracks browsing to serve targeted ads.\n" +
                    "- Stalkerware: monitors location, messages, and calls, often used by abusers.\n" +
                    "- Banking Trojans: specifically target online banking sessions.\n" +
                    "- System Monitors: record all activity including keystrokes and screenshots.\n\n" +
                    "**Real Example:**\n" +
                    "Pegasus spyware, developed by NSO Group, was found on the phones of South African journalists and activists. It exploited zero-click vulnerabilities in WhatsApp to install itself with no user interaction required.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Review all installed apps regularly and remove anything unrecognised.\n" +
                    "- Update your phone's OS immediately when updates are released.\n" +
                    "- Avoid free software from third-party sources outside official app stores.\n" +
                    "- Run Malwarebytes, which specifically detects spyware standard antivirus can miss.",

                "trojan" =>
                    "**Types of Trojans:**\n" +
                    "- Remote Access Trojan (RAT): gives the attacker full remote control of your device.\n" +
                    "- Banking Trojan: intercepts online banking sessions to steal credentials.\n" +
                    "- Downloader Trojan: once installed, downloads more malware onto your system.\n" +
                    "- Backdoor Trojan: creates a hidden entry point attackers can return to at any time.\n\n" +
                    "**Real Example:**\n" +
                    "The Zeus banking Trojan targeted South African banking customers by injecting fake form fields into legitimate banking websites. Victims entered their credentials into what appeared to be their bank's site and had their accounts drained.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Only install software from the developer's official website or trusted app stores.\n" +
                    "- Be suspicious of any software that asks for more permissions than it needs.\n" +
                    "- Use your bank's official app rather than a browser for online banking.\n" +
                    "- Keep antivirus enabled and run regular full system scans.",

                "keylogger" =>
                    "**Types of Keyloggers:**\n" +
                    "- Software Keylogger: runs silently in the background and sends keystrokes to an attacker.\n" +
                    "- Hardware Keylogger: a physical device plugged between the keyboard and USB port.\n" +
                    "- Kernel-based Keylogger: operates at OS level, extremely difficult to detect.\n" +
                    "- Browser-based Keylogger: injected into web pages to capture form input.\n\n" +
                    "**Real Example:**\n" +
                    "Hardware keyloggers were found on public computers at a South African university library. Students who logged into their university accounts had their credentials captured and their accounts later used to submit fake assignments.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Inspect shared computers for unknown devices between the keyboard and port.\n" +
                    "- Use a password manager as it auto-fills without typing, defeating keyloggers.\n" +
                    "- Enable 2FA so stolen passwords alone cannot grant account access.\n" +
                    "- Use an on-screen keyboard when entering credentials on shared machines.",

                "2fa" or "two factor" =>
                    "**Types of 2FA:**\n" +
                    "- SMS Code: a one-time code sent to your phone via text message.\n" +
                    "- Authenticator App: a time-based code from apps like Google Authenticator or Authy.\n" +
                    "- Hardware Key: a physical USB device like a YubiKey you plug in to authenticate.\n" +
                    "- Push Notification: an approve or deny prompt sent to your phone.\n" +
                    "- Biometric: fingerprint or face scan as a second factor.\n\n" +
                    "**Real Example:**\n" +
                    "A South African company required YubiKey hardware 2FA for all admin accounts. When an attacker obtained an admin password through a phishing attack, they were completely blocked because they did not have the physical key.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Enable 2FA on every account that supports it, starting with your email.\n" +
                    "- Prefer authenticator apps over SMS codes as SMS is vulnerable to SIM swap.\n" +
                    "- Never share an OTP with anyone on the phone, even someone claiming to be your bank.\n" +
                    "- If you get an unexpected 2FA prompt, deny it and change your password immediately.",

                "firewall" =>
                    "**Types of Firewalls:**\n" +
                    "- Packet Filtering Firewall: inspects individual data packets against rules.\n" +
                    "- Stateful Inspection Firewall: tracks the state of active connections for context.\n" +
                    "- Application Layer Firewall: inspects traffic at the application level (HTTP, FTP).\n" +
                    "- Next-Generation Firewall (NGFW): combines all of the above with threat intelligence.\n\n" +
                    "**Real Example:**\n" +
                    "A South African SME had no firewall configured on their router. An attacker on the same ISP network was able to scan and access their unprotected network shares, stealing three years of financial records.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Enable the built-in Windows Defender Firewall on all devices.\n" +
                    "- Configure your home router firewall and change the default admin password.\n" +
                    "- Block all incoming connections except those you specifically need.\n" +
                    "- For businesses, consider a next-generation firewall with intrusion detection.",

                "encryption" =>
                    "**Types of Encryption:**\n" +
                    "- Symmetric Encryption: same key is used to encrypt and decrypt (e.g. AES).\n" +
                    "- Asymmetric Encryption: uses a public key to encrypt and a private key to decrypt (e.g. RSA).\n" +
                    "- End-to-End Encryption (E2EE): only sender and recipient can read the message.\n" +
                    "- Transport Layer Security (TLS): encrypts data in transit between browser and server.\n\n" +
                    "**Real Example:**\n" +
                    "A South African online retailer that was still using HTTP (not HTTPS) had customer payment details intercepted by an attacker using a man-in-the-middle attack on a coffee shop WiFi network. Migrating to HTTPS with TLS would have encrypted the traffic and prevented the theft.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Always check for the padlock icon and HTTPS before entering any personal information.\n" +
                    "- Use messaging apps with end-to-end encryption such as Signal or WhatsApp.\n" +
                    "- Enable full disk encryption on your laptop (BitLocker on Windows, FileVault on Mac).\n" +
                    "- Use a VPN on public WiFi to encrypt all your internet traffic.",

                "vpn" =>
                    "**Types of VPNs:**\n" +
                    "- Remote Access VPN: lets individuals securely connect to a private network from anywhere.\n" +
                    "- Site-to-Site VPN: connects entire office networks securely over the internet.\n" +
                    "- Consumer VPN: encrypts your personal internet traffic and masks your IP address.\n" +
                    "- Split Tunnelling VPN: only routes some traffic through the VPN while the rest goes direct.\n\n" +
                    "**Real Example:**\n" +
                    "A remote worker at a South African company connected to a coffee shop WiFi without a VPN. An attacker on the same network intercepted their unencrypted connection and captured their company email credentials.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Always use a VPN on public WiFi networks such as at airports, malls, or coffee shops.\n" +
                    "- Choose reputable paid VPN providers like Mullvad, ProtonVPN, or NordVPN.\n" +
                    "- Avoid free VPNs as many log and sell your browsing data.\n" +
                    "- Ensure your VPN uses strong encryption protocols such as WireGuard or OpenVPN.",

                "privacy" =>
                    "**Types of Privacy Threats:**\n" +
                    "- Data Harvesting: apps and services collect excessive personal data.\n" +
                    "- Location Tracking: apps track your physical location continuously.\n" +
                    "- Behavioural Profiling: your online behaviour is analysed to build a detailed profile.\n" +
                    "- Data Broker Sales: your personal info is bought and sold without your knowledge.\n\n" +
                    "**Real Example:**\n" +
                    "A popular free flashlight app on the Google Play Store was found to be uploading users' GPS location, contact lists, and device identifiers to advertising servers. It had been downloaded over 50 million times.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Review and restrict app permissions, especially location, microphone, and contacts.\n" +
                    "- Use a privacy-focused browser like Firefox or Brave and search engine like DuckDuckGo.\n" +
                    "- Opt out of data sharing in app settings wherever possible.\n" +
                    "- Regularly audit which apps have access to your phone's sensors and data.",

                "scam" =>
                    "**Common Types of Scams in South Africa:**\n" +
                    "- Advance Fee Fraud (419 Scam): promises a large reward in exchange for upfront payment.\n" +
                    "- Romance Scam: a fake online relationship used to eventually ask for money.\n" +
                    "- Job Scam: fake job offers that ask for registration fees or personal documents.\n" +
                    "- Investment Scam: promises unrealistic returns on cryptocurrency or forex investments.\n" +
                    "- Lottery Scam: tells you that you won a prize you never entered.\n\n" +
                    "**Real Example:**\n" +
                    "A South African was approached on Facebook by someone claiming to be a wealthy overseas investor. After months of building trust, the scammer asked for R15,000 to cover 'bank transfer fees' to release a supposed investment. The victim transferred the money and never heard from the person again.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- If it sounds too good to be true, it absolutely is.\n" +
                    "- Never send money or share financial details with someone you have only met online.\n" +
                    "- Verify job offers by researching the company independently before sharing documents.\n" +
                    "- Report scams to the South African Police Service (SAPS) and the Banking Association.",

                "social engineering" =>
                    "**Types of Social Engineering:**\n" +
                    "- Pretexting: creating a fabricated scenario to extract information (e.g. posing as IT support).\n" +
                    "- Baiting: leaving infected USB drives in public places hoping someone plugs them in.\n" +
                    "- Tailgating: physically following an authorised person through a secured door.\n" +
                    "- Quid Pro Quo: offering a service (e.g. free tech support) in exchange for access or information.\n" +
                    "- Impersonation: pretending to be someone with authority such as a manager or auditor.\n\n" +
                    "**Real Example:**\n" +
                    "An attacker called a South African company's receptionist claiming to be from the IT department, saying there was an urgent server issue. They convinced the receptionist to read out the WiFi password and IT system login credentials over the phone.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Verify the identity of anyone requesting sensitive information, even if they seem legitimate.\n" +
                    "- Never plug in USB drives you find in public places.\n" +
                    "- Train yourself to recognise urgency and authority as manipulation tactics.\n" +
                    "- Report suspicious requests to your IT or security team immediately.",

                "data breach" =>
                    "**Types of Data Breaches:**\n" +
                    "- Hacking: attackers exploit vulnerabilities to steal data from databases.\n" +
                    "- Insider Threat: a current or former employee leaks or steals data.\n" +
                    "- Accidental Exposure: data is made public due to misconfiguration (e.g. open cloud storage).\n" +
                    "- Physical Theft: a laptop or device containing sensitive data is stolen.\n\n" +
                    "**Real Example:**\n" +
                    "In 2017, the personal records of approximately 30 million South Africans were found exposed on a publicly accessible web server. The database included full names, ID numbers, income details, and employer information and was linked to the property industry.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Check if your email has been in a breach at haveibeenpwned.com.\n" +
                    "- Use unique passwords per site so one breach does not cascade to all your accounts.\n" +
                    "- Enable login alerts on your accounts to detect unauthorised access early.\n" +
                    "- Place a fraud alert with South African credit bureaus if your ID number was exposed.",

                "backup" =>
                    "**Types of Backups:**\n" +
                    "- Full Backup: a complete copy of all data every time.\n" +
                    "- Incremental Backup: only backs up data that changed since the last backup.\n" +
                    "- Differential Backup: backs up all changes since the last full backup.\n" +
                    "- Cloud Backup: automatically syncs data to secure off-site cloud storage.\n" +
                    "- Offline Backup: an external drive kept physically disconnected from the network.\n\n" +
                    "**Real Example:**\n" +
                    "A Cape Town photographer had all client work encrypted by ransomware. Because they maintained a weekly offline external hard drive backup, they restored everything within hours and never paid the ransom.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Follow the 3-2-1 rule: 3 copies, on 2 different media, with 1 stored offsite or offline.\n" +
                    "- Test your backups by restoring from them at least every three months.\n" +
                    "- Keep at least one backup completely offline and disconnected from your network.\n" +
                    "- Enable automatic cloud backup for important documents through OneDrive or Google Drive.",

                "cloud security" =>
                    "**Types of Cloud Security Threats:**\n" +
                    "- Misconfiguration: publicly exposing storage buckets or databases by accident.\n" +
                    "- Insecure APIs: poorly secured application interfaces that attackers can exploit.\n" +
                    "- Account Hijacking: attackers gain access to cloud accounts through phishing or weak passwords.\n" +
                    "- Insider Threat: employees with cloud access intentionally or accidentally expose data.\n\n" +
                    "**Real Example:**\n" +
                    "A South African developer accidentally uploaded an AWS secret access key to a public GitHub repository. Within minutes, automated bots detected the key and used it to spin up hundreds of cloud servers for cryptocurrency mining, resulting in over R80,000 in unexpected cloud charges.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Enable MFA on all cloud service accounts without exception.\n" +
                    "- Set all cloud storage buckets to private by default and audit permissions regularly.\n" +
                    "- Never hardcode credentials in source code or upload them to public repositories.\n" +
                    "- Use your cloud provider's built-in security audit tools to detect misconfigurations.",

                "brute force" =>
                    "**Types of Brute Force Attacks:**\n" +
                    "- Simple Brute Force: systematically tries every possible character combination.\n" +
                    "- Dictionary Attack: tries a list of common words and known passwords.\n" +
                    "- Credential Stuffing: uses username and password pairs stolen from previous breaches.\n" +
                    "- Reverse Brute Force: uses one common password against millions of accounts.\n" +
                    "- Hybrid Attack: combines dictionary words with numbers and symbols.\n\n" +
                    "**Real Example:**\n" +
                    "A South African e-commerce site with no account lockout policy was hit by a credential stuffing attack. Attackers used 2 million username and password pairs leaked from a global breach and successfully accessed over 8,000 customer accounts within 48 hours.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Use long, complex, unique passwords that are not based on dictionary words.\n" +
                    "- Enable account lockout after a set number of failed login attempts.\n" +
                    "- Enable 2FA so that a correct password alone is not enough to log in.\n" +
                    "- Check haveibeenpwned.com to see if your credentials have been leaked.",

                "ddos" =>
                    "**Types of DDoS Attacks:**\n" +
                    "- Volumetric Attack: floods the network with massive traffic to overwhelm bandwidth.\n" +
                    "- Protocol Attack: exploits weaknesses in network protocols (e.g. SYN flood).\n" +
                    "- Application Layer Attack: targets specific web applications or APIs with high request rates.\n" +
                    "- Amplification Attack: uses misconfigured servers to amplify traffic volume.\n\n" +
                    "**Real Example:**\n" +
                    "Several South African banks including Absa and Standard Bank experienced DDoS attacks that made their online banking portals inaccessible for periods during peak business hours, preventing customers from making urgent transactions.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- For individuals: have alternative ways to bank (branch, ATM, phone) in case online banking is down.\n" +
                    "- For businesses: use a Content Delivery Network (CDN) and DDoS mitigation services like Cloudflare.\n" +
                    "- Have an incident response plan for service outages.\n" +
                    "- Monitor your network traffic for unusual spikes that may indicate an attack.",

                "fraud" =>
                    "**Types of Cyber Fraud:**\n" +
                    "- Business Email Compromise (BEC): attacker intercepts email to redirect payments.\n" +
                    "- Invoice Fraud: fake invoices sent to accounts payable departments.\n" +
                    "- Identity Fraud: stolen personal information used to open accounts or take loans.\n" +
                    "- SIM Swap Fraud: attacker transfers your phone number to their SIM to intercept OTPs.\n\n" +
                    "**Real Example:**\n" +
                    "A South African property company fell victim to BEC fraud. An attacker who had access to email communication between buyer and seller changed the bank account details in the final transfer instruction. The buyer transferred R1.2 million to the fraudster believing they were paying for their new home.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Always verify large payment instructions by calling the recipient on a known number.\n" +
                    "- Contact your mobile provider and enable SIM swap protection.\n" +
                    "- Monitor your credit report regularly for accounts you did not open.\n" +
                    "- Report suspected fraud immediately to your bank's fraud hotline.",

                "software update" =>
                    "**Why Updates Matter — What They Fix:**\n" +
                    "- Security Patches: fix known vulnerabilities attackers actively exploit.\n" +
                    "- Zero-Day Fixes: address vulnerabilities that were being exploited before a fix existed.\n" +
                    "- Browser Updates: patch rendering engine flaws that allow drive-by malware installs.\n" +
                    "- Firmware Updates: fix vulnerabilities in routers, cameras, and IoT devices.\n\n" +
                    "**Real Example:**\n" +
                    "The WannaCry ransomware of 2017 exploited a Windows vulnerability called EternalBlue. Microsoft had released a patch 60 days before the attack. Every organisation that had applied the update was protected. Those that had not lost access to critical systems across 150 countries.\n\n" +
                    "**Tips to Stay Safe:**\n" +
                    "- Enable automatic updates for Windows, macOS, and all applications.\n" +
                    "- Update your phone's OS as soon as updates are available.\n" +
                    "- Do not ignore update notifications on browsers, PDF readers, or office software.\n" +
                    "- Update your home router firmware regularly through its admin panel.",

                _ =>
                    $"Here are some key tips on {topic}:\n\n" +
                    string.Join("\n", GetAllTipsForTopic(topic))
            };

        
        private static string GetAllTipsForTopic(string topic)
        {
            var bank = BuildRandomResponses();
            if (bank.TryGetValue(topic, out var tips))
                return string.Join("\n\n", tips);
            return "I do not have additional details on that topic yet. Try asking about a specific aspect of it!";
        }

        
        //  RESPONSE DATA
        

        private static Dictionary<string, string> BuildResponses() =>
            new(StringComparer.OrdinalIgnoreCase)
            {
                //  GREETINGS 
                {"hi",          "Hi! How can I assist you today?"},
                {"hello",       "Hello! I am here to help you stay safe online."},
                {"hey",         "Hey there! Ready to learn about cybersecurity?"},
                {"how are you", "I am functioning optimally! Ready to help you stay safe online."},
                {"who are you", "I am Cyborg, your cybersecurity awareness bot!"},
                {"what can you do", "I can teach you about **passwords**, **phishing**, **malware**, **encryption**, **VPNs**, and much more. Just ask!"},

                //  PURPOSE 
                {"purpose", "My purpose is to educate you on **cybersecurity awareness** and best practices so you can stay safe in the digital world."},
                {"help",    "Try asking about: **password**, **phishing**, **malware**, **2fa**, **encryption**, **vpn**, **ransomware**, **firewall**, **privacy**, or **data breach**."},
                {"topics",  "Available topics: password, phishing, malware, ransomware, virus, trojan, spyware, keylogger, firewall, encryption, vpn, 2fa, mfa, privacy, data breach, backup, scam, social engineering, brute force, ddos, antivirus, cloud security."},

                //  PASSWORDS 
                {
                    "password",
                    "**What is a Password?**\n" +
                    "A password is a secret string of characters used to verify your identity when logging into an account or system.\n\n" +
                    "**How it works:**\n" +
                    "When you create a password, the system stores a hashed (scrambled) version of it. When you log in, your input is hashed and compared to the stored hash. If they match, access is granted.\n\n" +
                    "**Why it matters:**\n" +
                    "Weak or reused passwords are the number one cause of account takeovers. A strong password is your first line of defense."
                },
                {
                    "password manager",
                    "**What is a Password Manager?**\n" +
                    "A password manager is a secure application that generates, stores, and auto-fills strong unique passwords for all your accounts.\n\n" +
                    "**How it works:**\n" +
                    "It encrypts your password vault with a single master password. You only need to remember one strong password and the manager handles the rest.\n\n" +
                    "**Why it matters:**\n" +
                    "Without a password manager, people tend to reuse simple passwords. A manager eliminates that risk entirely."
                },
                {
                    "2fa",
                    "**What is Two-Factor Authentication (2FA)?**\n" +
                    "2FA is a security process that requires two separate forms of verification before granting access to an account.\n\n" +
                    "**How it works:**\n" +
                    "After entering your password (factor 1), you are prompted for a second factor such as a one-time SMS code, an authenticator app code, or a hardware key (factor 2). Both must be correct to log in.\n\n" +
                    "**Why it matters:**\n" +
                    "Even if an attacker steals your password, they cannot access your account without the second factor."
                },
                {
                    "mfa",
                    "**What is Multi-Factor Authentication (MFA)?**\n" +
                    "MFA is an extended version of 2FA that requires two or more verification methods from different categories: something you know, something you have, and something you are.\n\n" +
                    "**How it works:**\n" +
                    "Categories include: a password (know), a phone or hardware token (have), and a fingerprint or face scan (are). Using two or more categories makes unauthorised access extremely difficult.\n\n" +
                    "**Why it matters:**\n" +
                    "MFA is the gold standard for account security and is required by many compliance frameworks."
                },
                {
                    "otp",
                    "**What is a One-Time Password (OTP)?**\n" +
                    "An OTP is a temporary, single-use code sent to your phone or generated by an authenticator app to verify your identity.\n\n" +
                    "**How it works:**\n" +
                    "A server generates a time-based or counter-based code shared with your device. The code expires within 30 to 60 seconds, making it useless if intercepted too late.\n\n" +
                    "**Why it matters:**\n" +
                    "OTPs prevent replay attacks because each code can only be used once."
                },

                //  PHISHING 
                {
                    "phishing",
                    "**What is Phishing?**\n" +
                    "Phishing is a cyberattack where criminals impersonate trusted entities through fake emails, websites, or messages to trick you into revealing sensitive information like passwords or credit card numbers.\n\n" +
                    "**How it works:**\n" +
                    "An attacker sends a convincing fake email pretending to be your bank or a popular service. The email contains a link to a fraudulent website that looks identical to the real one. When you enter your credentials, the attacker captures them.\n\n" +
                    "**Why it matters:**\n" +
                    "Phishing is the most common cyberattack globally, responsible for over 80% of reported security incidents."
                },
                {
                    "spear phishing",
                    "**What is Spear Phishing?**\n" +
                    "Spear phishing is a highly targeted phishing attack aimed at a specific individual or organisation using personalised information to appear more convincing.\n\n" +
                    "**How it works:**\n" +
                    "Attackers research their target on social media and public sources, then craft a believable email using the target's name, job title, or recent activities to lower their guard.\n\n" +
                    "**Why it matters:**\n" +
                    "Because the message feels personal and legitimate, spear phishing has a far higher success rate than generic phishing."
                },
                {
                    "smishing",
                    "**What is Smishing?**\n" +
                    "Smishing is phishing carried out through SMS text messages instead of email.\n\n" +
                    "**How it works:**\n" +
                    "You receive a text claiming to be from your bank, a delivery company, or a government agency with an urgent link. Clicking the link takes you to a fake site or installs malware on your phone.\n\n" +
                    "**Why it matters:**\n" +
                    "People tend to trust text messages more than emails, making smishing highly effective."
                },
                {
                    "vishing",
                    "**What is Vishing?**\n" +
                    "Vishing is voice phishing where attackers call you impersonating a bank, tech support, or government official to extract personal information.\n\n" +
                    "**How it works:**\n" +
                    "The caller uses social pressure and urgency (e.g. 'Your account has been compromised, verify now') to manipulate you into giving out your PIN, password, or other sensitive details.\n\n" +
                    "**Why it matters:**\n" +
                    "Real-time voice communication creates pressure that makes people act without thinking."
                },
                {
                    "social engineering",
                    "**What is Social Engineering?**\n" +
                    "Social engineering is the psychological manipulation of people into performing actions or divulging confidential information, bypassing technical security measures entirely.\n\n" +
                    "**How it works:**\n" +
                    "Attackers exploit human emotions such as trust, fear, urgency, or curiosity. Common tactics include pretexting (creating a false scenario), baiting (leaving infected USB drives), and impersonation.\n\n" +
                    "**Why it matters:**\n" +
                    "Even the most secure technical systems can be bypassed by manipulating the humans who use them."
                },

                //  MALWARE 
                {
                    "malware",
                    "**What is Malware?**\n" +
                    "Malware (malicious software) is any program intentionally designed to disrupt, damage, or gain unauthorised access to a computer system.\n\n" +
                    "**How it works:**\n" +
                    "Malware enters your system through infected downloads, email attachments, malicious websites, or compromised USB drives. Once inside, it can steal data, encrypt files, spy on you, or use your device as part of an attack network.\n\n" +
                    "**Why it matters:**\n" +
                    "Malware affects millions of devices daily and is responsible for billions of rands in damages globally each year."
                },
                {
                    "virus",
                    "**What is a Computer Virus?**\n" +
                    "A computer virus is a type of malware that attaches itself to legitimate files or programs and spreads to other files when executed.\n\n" +
                    "**How it works:**\n" +
                    "When you open an infected file, the virus code runs and copies itself into other executable files. It can corrupt data, slow your system, display messages, or open backdoors for attackers.\n\n" +
                    "**Why it matters:**\n" +
                    "Unlike other malware, viruses self-replicate, meaning one infected file can quickly compromise your entire system."
                },
                {
                    "ransomware",
                    "**What is Ransomware?**\n" +
                    "Ransomware is malware that encrypts your files or locks your device and demands a ransom payment in exchange for restoring access.\n\n" +
                    "**How it works:**\n" +
                    "After infecting your system (usually via a phishing email or exploit), ransomware silently encrypts all your documents, photos, and files using a key only the attacker holds. A ransom note then appears demanding payment, often in cryptocurrency.\n\n" +
                    "**Why it matters:**\n" +
                    "Ransomware attacks have shut down hospitals, schools, and businesses. Paying does not guarantee file recovery."
                },
                {
                    "spyware",
                    "**What is Spyware?**\n" +
                    "Spyware is malware that secretly monitors your device activity and sends collected data to a third party without your knowledge or consent.\n\n" +
                    "**How it works:**\n" +
                    "It installs silently, often bundled with free software or through malicious ads. It then records browsing habits, keystrokes, login credentials, and personal communications.\n\n" +
                    "**Why it matters:**\n" +
                    "Spyware can lead to identity theft and financial fraud without you ever knowing it was there."
                },
                {
                    "trojan",
                    "**What is a Trojan?**\n" +
                    "A Trojan (or Trojan Horse) is malware disguised as legitimate software to trick you into installing it.\n\n" +
                    "**How it works:**\n" +
                    "Unlike viruses, Trojans do not self-replicate. Instead they rely on you to install them voluntarily. Once installed, they open a backdoor giving attackers remote access, download additional malware, or steal your data.\n\n" +
                    "**Why it matters:**\n" +
                    "Trojans are among the most common malware type because they rely on deception rather than exploiting technical vulnerabilities."
                },
                {
                    "keylogger",
                    "**What is a Keylogger?**\n" +
                    "A keylogger is software or hardware that records every keystroke you type on your keyboard, capturing passwords, messages, and other sensitive input.\n\n" +
                    "**How it works:**\n" +
                    "Software keyloggers run silently in the background and periodically send recorded data to an attacker. Hardware keyloggers are physical devices plugged between the keyboard and the computer.\n\n" +
                    "**Why it matters:**\n" +
                    "A keylogger bypasses strong passwords entirely because it captures what you type before any encryption is applied."
                },

                //  NETWORK SECURITY 
                {
                    "firewall",
                    "**What is a Firewall?**\n" +
                    "A firewall is a network security system that monitors and controls incoming and outgoing network traffic based on predefined security rules.\n\n" +
                    "**How it works:**\n" +
                    "A firewall acts as a barrier between your trusted internal network and untrusted external networks. It inspects each data packet and either allows or blocks it based on rules such as IP address, port, or protocol.\n\n" +
                    "**Why it matters:**\n" +
                    "Without a firewall, your device or network is openly accessible to any incoming connection, including attacks."
                },
                {
                    "encryption",
                    "**What is Encryption?**\n" +
                    "Encryption is the process of converting readable data (plaintext) into an unreadable scrambled format (ciphertext) that can only be decoded with the correct key.\n\n" +
                    "**How it works:**\n" +
                    "An encryption algorithm (like AES-256) uses a secret key to transform data mathematically. Only someone with the matching decryption key can reverse the process and read the original data.\n\n" +
                    "**Why it matters:**\n" +
                    "Encryption protects data in transit (like browsing) and at rest (like stored files) from being read by unauthorised parties."
                },
                {
                    "https",
                    "**What is HTTPS?**\n" +
                    "HTTPS (HyperText Transfer Protocol Secure) is the secure version of HTTP. It encrypts all data transmitted between your browser and a website using TLS (Transport Layer Security).\n\n" +
                    "**How it works:**\n" +
                    "When you visit an HTTPS site, your browser and the server perform a TLS handshake to establish an encrypted connection. All data exchanged is unreadable to anyone intercepting it in transit.\n\n" +
                    "**Why it matters:**\n" +
                    "HTTP sites transmit data in plaintext, meaning anyone on the same network can read your passwords and personal information."
                },
                {
                    "vpn",
                    "**What is a VPN?**\n" +
                    "A VPN (Virtual Private Network) creates an encrypted tunnel between your device and a remote server, masking your IP address and securing your internet traffic.\n\n" +
                    "**How it works:**\n" +
                    "When you connect to a VPN, all your internet traffic is routed through an encrypted tunnel to the VPN server. Websites see the VPN server's IP, not yours. Your ISP and others on the network only see encrypted data.\n\n" +
                    "**Why it matters:**\n" +
                    "On public WiFi, anyone on the same network can intercept unencrypted traffic. A VPN prevents this."
                },
                {
                    "public wifi",
                    "**What is the risk of Public WiFi?**\n" +
                    "Public WiFi networks (cafes, airports, hotels) are unsecured hotspots where multiple strangers share the same connection, creating significant security risks.\n\n" +
                    "**How it works:**\n" +
                    "On an unsecured network, attackers can use tools to intercept data packets (man-in-the-middle attacks), set up fake hotspots with convincing names, or sniff unencrypted traffic to steal login credentials.\n\n" +
                    "**Why it matters:**\n" +
                    "A single session on public WiFi without protection can expose your banking credentials, emails, and personal data."
                },

                //  DATA AND PRIVACY 
                {
                    "privacy",
                    "**What is Digital Privacy?**\n" +
                    "Digital privacy is your right and ability to control what personal information you share, with whom, and how it is used online.\n\n" +
                    "**How it works:**\n" +
                    "Apps, websites, and services collect data about you through cookies, account registration, location tracking, and behaviour profiling. Privacy settings and legal frameworks like POPIA and GDPR give you tools to limit this.\n\n" +
                    "**Why it matters:**\n" +
                    "Personal data is extremely valuable. It is sold to advertisers, used to manipulate you, or stolen and used for identity theft."
                },
                {
                    "data breach",
                    "**What is a Data Breach?**\n" +
                    "A data breach is a security incident where unauthorised individuals gain access to confidential, private, or sensitive data.\n\n" +
                    "**How it works:**\n" +
                    "Attackers exploit vulnerabilities in a company's systems through hacking, phishing, or insider threats to access databases containing user information such as names, emails, passwords, and payment details.\n\n" +
                    "**Why it matters:**\n" +
                    "Breached credentials are sold on the dark web and used to access your other accounts through credential stuffing attacks."
                },
                {
                    "backup",
                    "**What is a Data Backup?**\n" +
                    "A backup is a copy of your important data stored separately from the original so it can be restored if the original is lost, corrupted, or encrypted by ransomware.\n\n" +
                    "**How it works:**\n" +
                    "The industry-standard 3-2-1 rule means keeping 3 copies of your data, on 2 different storage types (e.g. hard drive and cloud), with 1 copy stored offsite or offline. Backups should be tested regularly to confirm they can actually be restored.\n\n" +
                    "**Why it matters:**\n" +
                    "Backups are your ultimate safety net against ransomware, hardware failure, accidental deletion, and natural disasters."
                },
                {
                    "cloud security",
                    "**What is Cloud Security?**\n" +
                    "Cloud security is the set of policies, technologies, and controls used to protect data, applications, and infrastructure hosted in cloud environments.\n\n" +
                    "**How it works:**\n" +
                    "Cloud providers like AWS, Azure, and Google Cloud secure the underlying infrastructure (shared responsibility model). You are responsible for securing what you put in the cloud: access controls, encryption of your data, and user permissions.\n\n" +
                    "**Why it matters:**\n" +
                    "Misconfigured cloud storage is one of the leading causes of data breaches, often exposing millions of records publicly."
                },
                {
                    "gdpr",
                    "**What is GDPR?**\n" +
                    "The General Data Protection Regulation (GDPR) is a European Union law that governs how organisations collect, process, and store personal data of EU citizens.\n\n" +
                    "**How it works:**\n" +
                    "Organisations must obtain explicit consent before collecting your data, must tell you what data they hold and why, must delete it on request (right to erasure), and must notify authorities within 72 hours of a data breach.\n\n" +
                    "**Why it matters:**\n" +
                    "In South Africa, POPIA (Protection of Personal Information Act) serves a similar purpose. Knowing your rights means you can challenge organisations that misuse your data."
                },

                //  ATTACKS 
                {
                    "cyber attack",
                    "**What is a Cyber Attack?**\n" +
                    "A cyber attack is a deliberate attempt by individuals or groups to breach the information systems of another person or organisation with malicious intent.\n\n" +
                    "**How it works:**\n" +
                    "Attackers may use malware, phishing, exploits, or social engineering to gain unauthorised access, steal data, disrupt services, or cause financial damage.\n\n" +
                    "**Why it matters:**\n" +
                    "South Africa ranks among the top five most targeted countries in Africa for cyberattacks, costing billions annually."
                },
                {
                    "ddos",
                    "**What is a DDoS Attack?**\n" +
                    "A Distributed Denial of Service (DDoS) attack floods a target server or network with massive amounts of fake traffic to overwhelm it and cause it to crash or become unavailable.\n\n" +
                    "**How it works:**\n" +
                    "Attackers use a botnet (a network of thousands of infected devices) to simultaneously send requests to the target. The server becomes overwhelmed and cannot serve legitimate users.\n\n" +
                    "**Why it matters:**\n" +
                    "DDoS attacks can take down banking websites, hospitals, and government services, causing serious real-world harm."
                },
                {
                    "brute force",
                    "**What is a Brute Force Attack?**\n" +
                    "A brute force attack is a trial-and-error method used to decode encrypted data, crack passwords, or find hidden web pages by systematically trying every possible combination.\n\n" +
                    "**How it works:**\n" +
                    "Automated tools can test billions of password combinations per second. Simple passwords like '123456' or 'password' can be cracked in milliseconds. Longer, complex passwords take exponentially longer.\n\n" +
                    "**Why it matters:**\n" +
                    "Account lockout policies (blocking access after several failed attempts) and strong passwords are the primary defenses."
                },
                {
                    "scam",
                    "**What is an Online Scam?**\n" +
                    "An online scam is a fraudulent scheme carried out over the internet designed to deceive you into giving away money, personal information, or account access.\n\n" +
                    "**How it works:**\n" +
                    "Common scams include fake prize notifications, job offer scams, romance scams, and investment fraud. They exploit trust, greed, urgency, or loneliness to manipulate victims.\n\n" +
                    "**Why it matters:**\n" +
                    "South Africans lose hundreds of millions of rands to online scams each year. If something seems too good to be true, it almost certainly is."
                },
                {
                    "fraud",
                    "**What is Cyber Fraud?**\n" +
                    "Cyber fraud is the use of digital technology to deceive individuals or organisations for financial gain.\n\n" +
                    "**How it works:**\n" +
                    "Fraudsters impersonate banks, businesses, or officials to convince victims to transfer money, share account details, or approve fake transactions. Business Email Compromise (BEC) is a major form where attackers impersonate company executives.\n\n" +
                    "**Why it matters:**\n" +
                    "Fraud losses are rarely recovered. Vigilance and verification before any financial transaction is essential."
                },

                //  PROTECTIVE TOOLS 
                {
                    "antivirus",
                    "**What is Antivirus Software?**\n" +
                    "Antivirus software is a program designed to detect, prevent, and remove malicious software from your computer.\n\n" +
                    "**How it works:**\n" +
                    "It uses signature-based detection (comparing files against a database of known malware) and heuristic analysis (identifying suspicious behaviour patterns) to catch both known and new threats. Real-time protection monitors your system continuously.\n\n" +
                    "**Why it matters:**\n" +
                    "Antivirus is a foundational layer of defense. While not foolproof, it catches the vast majority of common threats automatically."
                },
                {
                    "zero trust",
                    "**What is Zero Trust Security?**\n" +
                    "Zero Trust is a security model based on the principle of 'never trust, always verify', meaning no user or device is automatically trusted, even inside the network.\n\n" +
                    "**How it works:**\n" +
                    "Every access request must be authenticated and authorised regardless of where it originates. Continuous verification, least-privilege access (only the minimum permissions needed), and micro-segmentation (isolating network areas) are key components.\n\n" +
                    "**Why it matters:**\n" +
                    "Traditional perimeter security assumes everyone inside the network is safe. Zero Trust acknowledges that breaches happen and limits the damage."
                },
                {
                    "online safety",
                    "**What is Online Safety?**\n" +
                    "Online safety is the practice of protecting yourself and others from harm when using the internet, including protecting your data, identity, finances, and wellbeing.\n\n" +
                    "**How it works:\n" +
                    "It involves a combination of technical measures (strong passwords, 2FA, VPN, antivirus) and behavioural habits (thinking before clicking, verifying sources, keeping software updated, and being cautious about what you share online).\n\n" +
                    "**Why it matters:**\n" +
                    "Most cyberattacks succeed because of human error. Building good online habits is the single most effective security measure available."
                },
                {
                    "software update",
                    "**What is a Software Update?**\n" +
                    "A software update (or patch) is a released fix from a software developer that addresses bugs, performance issues, or security vulnerabilities in their product.\n\n" +
                    "**How it works:**\n" +
                    "When a vulnerability is discovered in software, attackers race to exploit it before users patch it. Developers release updates to close those gaps. Enabling auto-updates ensures your system receives fixes as soon as they are available.\n\n" +
                    "**Why it matters:**\n" +
                    "The infamous WannaCry ransomware attack infected over 230,000 computers worldwide, all running an unpatched version of Windows."
                },

                //  EXITS 
                {"exit",      "Goodbye! Stay safe online."},
                {"bye",       "Stay vigilant! Come back anytime to learn more."},
                {"thank you", "You are welcome! Keep practising good security habits."},
                {"thanks",    "Anytime! Your security is worth the effort."},
            };

        
        private static Dictionary<string, List<string>> BuildRandomResponses() =>
            new(StringComparer.OrdinalIgnoreCase)
            {
                //  PASSWORD EXAMPLES AND TIPS 
                ["password"] = new()
                {
                    "Example: The password 'fluffy123' can be cracked in under a second. The passphrase 'Coffee!Rainy#Mountain7' would take centuries.\n\nTip: Use a password manager like Bitwarden or 1Password to generate and remember complex passwords for you.",
                    "Example: In the 2012 LinkedIn breach, 117 million passwords were leaked. Users who reused that password on other sites had all those accounts compromised too.\n\nTip: Never reuse passwords across sites. One breach should never cascade into many.",
                    "Example: Credential stuffing tools automatically test leaked username/password pairs across thousands of sites in minutes.\n\nTip: Check if your email has appeared in a breach at haveibeenpwned.com and change those passwords immediately.",
                    "Example: 'password', '123456', and 'qwerty' appear in virtually every brute force wordlist and are cracked instantly.\n\nTip: A strong password is at least 12 characters, mixes uppercase, lowercase, numbers, and symbols, and is unique to that one account.",
                    "Example: A hardware key like a YubiKey paired with a strong password means an attacker needs both your password and the physical key to log in.\n\nTip: Enable 2FA on every account that supports it, especially email, banking, and social media.",
                },

                //  2FA EXAMPLES AND TIPS 
                ["2fa"] = new()
                {
                    "Example: Your Gmail password is stolen in a phishing attack. Because you have 2FA enabled via Google Authenticator, the attacker cannot log in without the 6-digit code that only your phone generates.\n\nTip: Use an authenticator app (Google Authenticator, Authy) rather than SMS where possible, as SIM-swap attacks can intercept SMS codes.",
                    "Example: A banking app sends a one-time PIN to your phone before allowing large transfers. Even if your online banking password is stolen, the attacker cannot approve the transfer.\n\nTip: Enable 2FA on your most sensitive accounts first: email, banking, and your password manager.",
                    "Example: SMS-based 2FA was used by a South African user whose SIM was swapped by a fraudster who then intercepted all OTPs and drained their bank account.\n\nTip: Where possible, use app-based or hardware-based 2FA instead of SMS to protect against SIM-swap fraud.",
                },

                //  PHISHING EXAMPLES AND TIPS 
                ["phishing"] = new()
                {
                    "Example: You receive an email from 'support@paypa1.com' saying your account is suspended and you must verify it urgently. The link leads to a fake PayPal page.\n\nTip: Always hover over links before clicking to see the actual URL. Check the sender domain character by character.",
                    "Example: A South African university student received an email claiming to be from NSFAS asking for banking details to process their bursary. The email was fraudulent.\n\nTip: Government and financial institutions will never ask for your password or full banking details via email.",
                    "Example: An employee receives a 'failed delivery' notification that looks exactly like a DHL email. Clicking the link installs ransomware.\n\nTip: If you did not expect a delivery notification, go directly to the courier website by typing the URL, never through a link in an email.",
                    "Example: 'Your account will be closed in 24 hours unless you verify now!' is a classic urgency tactic designed to make you act before thinking.\n\nTip: Slow down when you feel urgency. Legitimate organisations give you time to verify requests through official channels.",
                    "Example: A phishing email passes spam filters because it comes from a compromised legitimate email account belonging to a colleague.\n\nTip: Even if you recognise the sender, be suspicious of unexpected requests for credentials, money, or sensitive information. Verify by calling the person directly.",
                },

                //  MALWARE EXAMPLES AND TIPS 
                ["malware"] = new()
                {
                    "Example: A user downloads a free cracked version of Microsoft Office from a torrent site. The installer silently installs a keylogger that steals banking passwords over several months.\n\nTip: Only download software from official sources. The cost of a legitimate license is far less than the cost of a breach.",
                    "Example: An employee plugs in a USB drive they found in the company car park (a baiting attack). The USB auto-runs malware that gives an attacker remote access to the corporate network.\n\nTip: Never plug in unknown USB devices. Treat found storage devices as potentially weaponised.",
                    "Example: The NotPetya malware (2017) spread through a legitimate Ukrainian accounting software update and caused over 10 billion dollars in damage globally.\n\nTip: Keep all software updated including third-party applications, not just your operating system.",
                    "Example: A macro-enabled Word document sent as an invoice installs a banking Trojan when the user enables macros as instructed in the document.\n\nTip: Disable macros by default in Microsoft Office. Legitimate invoices do not require you to enable macros.",
                    "Example: Malwarebytes detected and removed over 8 million malware threats in a single month in South Africa alone.\n\nTip: Run a reputable antivirus and schedule weekly full-system scans in addition to real-time protection.",
                },

                //  RANSOMWARE EXAMPLES AND TIPS 
                ["ransomware"] = new()
                {
                    "Example: The WannaCry ransomware (2017) infected the UK National Health Service, forcing hospitals to cancel thousands of appointments and operations because they ran unpatched Windows XP.\n\nTip: Apply security patches promptly. Outdated systems are the primary target for ransomware campaigns.",
                    "Example: A small business owner received a ransom demand for R50,000 worth of Bitcoin after ransomware encrypted all their client files and backups connected to the network.\n\nTip: Keep at least one backup completely offline or disconnected from your network. Ransomware cannot encrypt what it cannot reach.",
                    "Example: The Colonial Pipeline attack (2021) used ransomware to shut down fuel supplies across the eastern United States and resulted in a 4.4 million dollar ransom payment.\n\nTip: Never pay the ransom. Payment encourages further attacks and does not guarantee your files will be returned.",
                    "Example: Ransomware often lies dormant for weeks or months before activating, silently spreading through a network and encrypting backups before triggering.\n\nTip: Use the 3-2-1 backup rule: 3 copies, 2 different media types, 1 stored offsite or offline.",
                    "Example: An accounting firm's ransomware infection started with a single phishing email opened on a Friday afternoon. By Monday morning all 200 computers on the network were encrypted.\n\nTip: Network segmentation limits how far ransomware can spread. Critical systems should be isolated from general user networks.",
                },

                //  FIREWALL EXAMPLES AND TIPS 
                ["firewall"] = new()
                {
                    "Example: Without a firewall, a home router with default settings allowed attackers to access a smart home camera network and spy on a family for months.\n\nTip: Enable your router's built-in firewall, change default admin credentials, and disable remote management unless needed.",
                    "Example: A company firewall rule blocked outbound connections on unusual ports, preventing a piece of malware from contacting its command-and-control server and receiving further instructions.\n\nTip: Configure your firewall to block all outbound traffic by default and only allow known, necessary connections.",
                    "Example: Windows Firewall blocked an unauthorised remote desktop connection attempt that would have given an attacker full control of a laptop.\n\nTip: Keep your operating system firewall enabled at all times, even when using third-party security software.",
                },

                //  ENCRYPTION EXAMPLES AND TIPS 
                ["encryption"] = new()
                {
                    "Example: A laptop containing patient records was stolen from a hospital. Because the drive was encrypted with BitLocker, the data was completely unreadable to the thief.\n\nTip: Enable full-disk encryption on all your devices. Windows BitLocker and macOS FileVault are built in and free.",
                    "Example: Messaging apps like WhatsApp and Signal use end-to-end encryption, meaning only you and the recipient can read your messages, not even the app provider.\n\nTip: Use encrypted messaging apps for sensitive communications, especially for business or financial discussions.",
                    "Example: An unencrypted HTTP website for a South African government department was intercepted and the login credentials of employees were captured by an attacker on the same network.\n\nTip: Always verify HTTPS and a valid padlock before entering any credentials. Never log in on HTTP sites.",
                },

                //  VPN EXAMPLES AND TIPS 
                ["vpn"] = new()
                {
                    "Example: A journalist working from a hotel connected to the public WiFi without a VPN. An attacker on the same network captured their email credentials using a packet sniffer.\n\nTip: Enable your VPN before connecting to any public or untrusted WiFi, even hotel or conference networks.",
                    "Example: A remote worker connected to their company network via VPN, ensuring that all their work traffic was encrypted even when working from a coffee shop.\n\nTip: Use your organisation's VPN for all work activity when outside the office.",
                    "Example: A user used a free VPN that was later found to be logging and selling all browsing data to third-party advertisers.\n\nTip: Choose reputable paid VPN providers with verified no-log policies. Free VPNs often monetise your data.",
                },

                //  PRIVACY EXAMPLES AND TIPS 
                ["privacy"] = new()
                {
                    "Example: A mobile flashlight app requested access to contacts, microphone, and location. These permissions had no legitimate purpose and the app was harvesting data to sell.\n\nTip: Review app permissions regularly and revoke anything unnecessary. Ask yourself: does this app actually need this permission?",
                    "Example: A South African social media user's full date of birth, phone number, ID number, and address were scraped from their public profile and used to open fraudulent accounts in their name.\n\nTip: Limit personal information on public profiles. Avoid posting your full date of birth, ID number, address, or financial information.",
                    "Example: Third-party cookies tracked a user across hundreds of websites, building a detailed profile used to serve targeted political advertising.\n\nTip: Use a privacy-focused browser like Firefox or Brave, enable 'do not track', and consider a browser extension like uBlock Origin.",
                    "Example: A data broker was found selling South African citizens' personal information including home addresses and employment history without consent.\n\nTip: Under POPIA, you have the right to request that organisations delete your personal information. Exercise this right.",
                },

                //  DATA BREACH EXAMPLES AND TIPS 
                ["data breach"] = new()
                {
                    "Example: The 2022 TransUnion South Africa breach exposed the personal data of 54 million South Africans including ID numbers, credit scores, and contact details.\n\nTip: Check haveibeenpwned.com regularly to see if your email has appeared in a known data breach.",
                    "Example: A healthcare provider's breach exposed patient medical records. The data was used to fraudulently claim insurance and extort patients.\n\nTip: Enable breach notifications from your email provider and change passwords immediately if you appear in a breach.",
                    "Example: Credential stuffing tools use breached username and password lists to automatically test access across thousands of websites in hours.\n\nTip: Using a unique password for every account ensures that a breach on one site cannot compromise your other accounts.",
                },

                //  BACKUP EXAMPLES AND TIPS 
                ["backup"] = new()
                {
                    "Example: A freelance designer lost three years of client work when their laptop was stolen and they had no backup. A simple cloud backup would have recovered everything.\n\nTip: Set up automatic cloud backups using services like OneDrive, Google Drive, or Backblaze for continuous protection.",
                    "Example: A company infected by ransomware was able to restore all systems from an offline backup within 24 hours without paying any ransom.\n\nTip: Test your backups regularly by actually restoring files. A backup you have never tested is a backup you cannot trust.",
                    "Example: A school's network backup was also encrypted by ransomware because the backup drive was permanently connected to the server.\n\nTip: Follow the 3-2-1 rule. At least one copy must be offline or offsite to be safe from ransomware and physical disasters.",
                },

                //  SCAM EXAMPLES AND TIPS 
                ["scam"] = new()
                {
                    "Example: A South African man was convinced by a 'romantic partner' he met online to send R200,000 over six months to help with a fake emergency. This is a romance scam.\n\nTip: Never send money to someone you have not met in person, regardless of how well you feel you know them online.",
                    "Example: A fake Capitec SMS told a user their account was compromised and to call an urgent number. The number connected to a fraudster who obtained all their banking details.\n\nTip: Never call phone numbers provided in unsolicited messages. Look up your bank's official number from their website or the back of your card.",
                    "Example: A job offer scam sent to university students promised R50,000 per month for minimal remote work, requiring only an upfront 'registration fee'.\n\nTip: Legitimate employers never ask you to pay money upfront. If a job offer requires payment, it is a scam.",
                    "Example: An advance fee scam email claimed a Nigerian prince needed help moving millions of dollars and offered a percentage in return for bank details.\n\nTip: Any unexpected offer of large sums of money in exchange for personal or financial information is a scam without exception.",
                },

                //  SOCIAL ENGINEERING EXAMPLES AND TIPS 
                ["social engineering"] = new()
                {
                    "Example: An attacker called an IT help desk pretending to be a new employee locked out of their account. Using urgency and fake details gathered from LinkedIn, they convinced the agent to reset the account without verification.\n\nTip: Always follow identity verification procedures even under pressure. Urgency is a social engineering tactic.",
                    "Example: An attacker tailgated (followed closely behind) an employee through a secure door without badging in, gaining physical access to a server room.\n\nTip: Never allow unknown individuals to follow you through secured doors. Physical security is part of cybersecurity.",
                    "Example: USB drives loaded with malware were scattered in a hospital car park. Curious employees plugged them in, infecting the network. This is called a baiting attack.\n\nTip: Never plug in a USB device you found or received unexpectedly. Treat unknown storage media as a potential weapon.",
                },

                //  BRUTE FORCE EXAMPLES AND TIPS 
                ["brute force"] = new()
                {
                    "Example: A tool called Hydra can test thousands of password combinations per second against login pages. A 6-character lowercase password can be cracked in minutes.\n\nTip: Use passwords of at least 12 characters mixing uppercase, lowercase, numbers, and symbols to make brute force attacks impractical.",
                    "Example: An attacker used a dictionary attack (a brute force variant using common words) to crack the admin password 'Welcome1' on a company's remote access portal.\n\nTip: Enable account lockout policies that block access after 5 failed login attempts to stop automated brute force tools.",
                    "Example: Rate limiting on a banking app blocked an automated tool that was attempting 10,000 password combinations per minute, preventing account compromise.\n\nTip: Use 2FA on all important accounts. Even if an attacker cracks your password through brute force, 2FA blocks access.",
                },

                //  DDOS EXAMPLES AND TIPS 
                ["ddos"] = new()
                {
                    "Example: In 2020, a DDoS attack against a major South African internet service provider disrupted connectivity for thousands of customers for several hours.\n\nTip: Individuals cannot fully prevent being targeted, but using a reputable hosting provider with DDoS mitigation protects your websites and services.",
                    "Example: The 2016 Mirai botnet attack used 600,000 infected IoT devices (cameras, routers) to launch a DDoS attack that took down major websites including Twitter and Netflix.\n\nTip: Secure your IoT devices: change default passwords, update firmware, and segment them from your main network to prevent them from being recruited into botnets.",
                },

                //  ANTIVIRUS EXAMPLES AND TIPS 
                ["antivirus"] = new()
                {
                    "Example: Windows Defender (built into Windows 10 and 11) detected and quarantined a keylogger that arrived as an email attachment before it could execute.\n\nTip: You do not need expensive third-party antivirus. Windows Defender is highly rated and free. Keep it enabled and updated.",
                    "Example: An outdated antivirus with a 6-month-old signature database missed a new ransomware variant that a fully updated version would have caught.\n\nTip: Enable automatic antivirus definition updates. New malware is released daily and an outdated database leaves you unprotected.",
                    "Example: A user disabled their antivirus temporarily to install a game and forgot to re-enable it. Their system was infected within 20 minutes of browsing.\n\nTip: Never permanently disable antivirus. If software requires you to disable it to install, that is a major red flag.",
                },

                //  ONLINE SAFETY EXAMPLES AND TIPS 
                ["online safety"] = new()
                {
                    "Example: A teenager shared their school name, suburb, and daily routine publicly on social media. A predator used this information to locate and approach them.\n\nTip: Treat your personal location, daily schedule, and identifying details as private. Review your social media privacy settings now.",
                    "Example: A user clicked a 'You have won an iPhone' popup on a gaming site, which redirected through several sites and installed adware on their browser.\n\nTip: If a website shows unexpected popups claiming you have won a prize, close the browser tab immediately and run an antivirus scan.",
                    "Example: A student used their university email and password on a shopping site. When the shopping site was breached, attackers used those same credentials to access the university network.\n\nTip: Use your work or school email address only for work or school. Use separate personal email addresses and unique passwords for every service.",
                },

                //  VIRUS EXAMPLES AND TIPS 
                ["virus"] = new()
                {
                    "Example: A student downloaded a pirated essay-writing tool. The executable was infected with a virus that spread to every USB drive plugged into the computer, infecting other students' devices at their school.\n\nTip: Only download software from official, verified sources. Pirated or cracked software is one of the most common carriers of viruses.",
                    "Example: The ILOVEYOU virus (2000) spread via email as an attachment and overwrote files on over 50 million computers worldwide within 10 days, causing an estimated 10 billion dollars in damage.\n\nTip: Never open email attachments from unknown senders, especially executable files (.exe, .bat, .vbs). Even documents can contain macro viruses.",
                    "Example: A virus disguised as a screensaver corrupted a company's accounting files, causing weeks of downtime and significant financial loss.\n\nTip: Enable real-time antivirus protection and schedule weekly full-system scans to catch viruses before they cause damage.",
                    "Example: A boot sector virus infected a PC through an old floppy disk and prevented Windows from loading, locking the user out of all their files.\n\nTip: Keep your operating system and antivirus updated. Modern antivirus tools scan boot sectors automatically during startup.",
                },

                //  TROJAN EXAMPLES AND TIPS 
                ["trojan"] = new()
                {
                    "Example: A user downloaded a free 'system cleaner' app from a third-party website. It appeared to work normally but silently gave attackers remote access to the computer for months.\n\nTip: Only install software from official app stores or the developer's official website. Read reviews and check permissions before installing anything.",
                    "Example: The Zeus Trojan targeted online banking users by injecting fake form fields into banking websites, capturing account numbers and PINs as they were typed.\n\nTip: Use your bank's official app rather than a browser for online banking. Apps are harder to tamper with than web pages.",
                    "Example: A Trojan disguised as a popular video game mod on a forum gave attackers access to a teenager's Steam account, which was then used to steal and resell in-game items.\n\nTip: Download game mods and third-party software only from well-known, established communities. If download links seem unofficial, do not use them.",
                    "Example: Remote Access Trojans (RATs) allow attackers to turn on your webcam and microphone silently. Several South African users reported being blackmailed with footage recorded without their knowledge.\n\nTip: Cover your webcam when not in use and review which applications have permission to access your camera and microphone.",
                },

                //  SPYWARE EXAMPLES AND TIPS 
                ["spyware"] = new()
                {
                    "Example: A free PDF converter app installed spyware that monitored every website visited and sent browsing history to advertising companies without the user's knowledge.\n\nTip: Be very cautious with free tools that offer services that should cost money. If the product is free, your data is often the product.",
                    "Example: Stalkerware (a form of spyware) was secretly installed on a domestic abuse victim's phone by their abuser, tracking their location and reading all messages.\n\nTip: Regularly review all installed apps on your phone. If you find apps you did not install, remove them immediately and seek help if you feel unsafe.",
                    "Example: Commercial spyware called Pegasus was used to target journalists, activists, and politicians by exploiting vulnerabilities in WhatsApp to install itself without any user interaction.\n\nTip: Keep your phone's operating system and all apps updated. Zero-click spyware exploits are patched quickly once discovered.",
                    "Example: A user's browsing was monitored by spyware bundled with a browser toolbar they installed for convenience. Their online banking session was captured and their account was drained.\n\nTip: Avoid installing browser toolbars or extensions from unknown sources. Review your installed browser extensions regularly and remove any you do not recognise.",
                },

                //  KEYLOGGER EXAMPLES AND TIPS 
                ["keylogger"] = new()
                {
                    "Example: A hardware keylogger was plugged into a shared office computer between the keyboard and the USB port. It silently recorded all keystrokes including passwords for three months before being discovered.\n\nTip: In shared or public environments, check for unfamiliar devices plugged into computers before use. Use on-screen keyboards for entering sensitive passwords on shared machines.",
                    "Example: A keylogger installed via a phishing email attachment captured an employee's domain credentials, giving attackers access to the company's entire internal network.\n\nTip: Enable 2FA on all accounts. Even if a keylogger steals your password, the attacker cannot log in without the second factor.",
                    "Example: A student's keylogger infection began after they downloaded a 'free' essay-checker tool. Their university login, email, and social media passwords were all stolen within days.\n\nTip: Use a password manager. It auto-fills credentials without typing them, making keyloggers unable to capture your passwords through keystroke recording.",
                    "Example: Parental control software with keylogging features was repurposed by abusers to monitor partners. The keylogger ran invisibly and could not be found in the normal list of installed programs.\n\nTip: Run regular antivirus and anti-spyware scans. Use tools like Malwarebytes which specifically detect keyloggers and stalkerware that standard antivirus may miss.",
                },

                //  MFA EXAMPLES AND TIPS 
                ["mfa"] = new()
                {
                    "Example: A company required MFA using a hardware YubiKey for all administrator accounts. An attacker who obtained an admin password through phishing was completely blocked because they did not have the physical key.\n\nTip: For your most sensitive accounts (email, banking, work systems) use hardware-based MFA like a YubiKey for the strongest possible protection.",
                    "Example: A healthcare organisation implemented MFA across all staff accounts after a breach. Subsequent phishing campaigns that successfully stole passwords failed to compromise a single account because the second factor blocked all access attempts.\n\nTip: Enable MFA on every account that supports it, starting with your email. If your email is compromised, every other account can be reset through it.",
                    "Example: An attacker who stole a user's password attempted to log in from a different country. The MFA app sent an approval request to the user's phone, who denied it and immediately changed their password.\n\nTip: If you receive an unexpected MFA request you did not initiate, deny it immediately and change your password. Someone has your password and is attempting to log in.",
                },

                //  OTP EXAMPLES AND TIPS 
                ["otp"] = new()
                {
                    "Example: A fraudster called a South African bank customer pretending to be bank fraud prevention staff and convinced them to share the OTP they had just received, then transferred R85,000 from their account.\n\nTip: Banks, government bodies, and legitimate organisations will NEVER ask you to share an OTP over the phone or via message. An OTP request you did not initiate means someone is trying to access your account.",
                    "Example: A time-based OTP from Google Authenticator expires every 30 seconds. An attacker who intercepted the code via a phishing site found it was already expired by the time they tried to use it.\n\nTip: Use authenticator apps (Google Authenticator, Authy, Microsoft Authenticator) instead of SMS OTPs. App-generated codes are not vulnerable to SIM-swap attacks.",
                    "Example: A SIM-swap fraud victim had their phone number transferred to the attacker's SIM. All SMS OTPs for their banking, email, and social media then went to the attacker's phone.\n\nTip: Contact your mobile provider and enable SIM-swap protection or a SIM lock PIN. Switch from SMS-based OTPs to app-based ones wherever possible.",
                },

                //  SMISHING EXAMPLES AND TIPS 
                ["smishing"] = new()
                {
                    "Example: Thousands of South Africans received fake SARS (South African Revenue Service) SMSes claiming they were owed a tax refund. Clicking the link led to a fake SARS website that harvested banking details.\n\nTip: SARS and other government agencies communicate through official channels. Always navigate to government websites by typing the URL directly, never through a link in an SMS.",
                    "Example: A fake Courier Guy SMS told a recipient to pay a R35 customs fee to release their package. The payment link led to a page that captured full credit card details.\n\nTip: Legitimate courier companies will not ask for payment via an SMS link. Go directly to the courier's official website and enter your tracking number to verify any communication.",
                    "Example: A smishing campaign sent fake bank alerts claiming unusual activity. The link directed users to a convincing replica of a major South African bank's login page.\n\nTip: Your bank will never ask you to verify your account through an SMS link. If you are worried about your account, call the number on the back of your card or go directly to the bank's official website.",
                },

                //  VISHING EXAMPLES AND TIPS 
                ["vishing"] = new()
                {
                    "Example: A caller claiming to be from Microsoft Support told a user their computer was sending error reports. They convinced the user to install remote access software, then stole files and demanded payment to 'fix' the computer.\n\nTip: Microsoft, Apple, and other tech companies will never call you unsolicited about your computer. Hang up immediately and call the company's official number if you are concerned.",
                    "Example: A fraudster called a company employee claiming to be from their IT department and asked them to confirm their network password 'for a system upgrade'. The employee complied and the attacker used the credentials to access the company network.\n\nTip: Your IT department will never ask for your password over the phone. If someone calls asking for credentials, hang up and report it to your actual IT team immediately.",
                    "Example: A pensioner in Johannesburg received a call from someone claiming to be SAPS (South African Police Service) stating their bank account had been flagged for fraud. In a panic, they provided all their banking details.\n\nTip: Government agencies and police will never ask for your banking details over the phone. If you receive such a call, hang up, take a breath, and call the official number of the agency directly to verify.",
                },

                //  SPEAR PHISHING EXAMPLES AND TIPS 
                ["spear phishing"] = new()
                {
                    "Example: A CFO received an email that appeared to come from the CEO, addressed them by name, referenced a current project, and asked them to urgently approve a wire transfer. The email domain was one letter off the real one. The company lost R2 million.\n\nTip: Always verify urgent financial requests through a separate communication channel such as a phone call. Check email domains character by character, not just the display name.",
                    "Example: An attacker researched a target's LinkedIn profile, found their manager's name, and sent a spear phishing email from a convincing address referencing a real upcoming meeting, asking for VPN credentials.\n\nTip: Reduce your public digital footprint on LinkedIn and social media. The less personal and professional information available publicly, the harder it is for attackers to craft convincing targeted emails.",
                    "Example: A university student received an email apparently from their professor with a OneDrive link to assignment feedback. The link led to a fake Microsoft login page that stole their university credentials.\n\nTip: Hover over links before clicking to verify the actual URL. If a link asks you to log in to a service you are not expecting to use, go directly to that service's website instead of using the link.",
                },

                //  PASSWORD MANAGER EXAMPLES AND TIPS 
                ["password manager"] = new()
                {
                    "Example: A security researcher analysed 1,000 people's passwords and found 73% reused the same password on at least five sites. A single breach gave attackers access to all five accounts. Password manager users had unique passwords for every site.\n\nTip: Start using a free password manager like Bitwarden today. Import your existing passwords, let it identify reused or weak ones, and replace them one by one.",
                    "Example: A LastPass user's master password was strong and unique. Even when LastPass suffered a breach in 2022, the attacker could not decrypt any stored passwords without the user's master password.\n\nTip: Choose a password manager with zero-knowledge encryption, meaning even the provider cannot read your passwords. Bitwarden and 1Password both use this model.",
                    "Example: An employee used a password manager across all company systems. When they left the company, IT simply revoked access to the shared vault rather than trying to track down dozens of individual account passwords.\n\nTip: Use a password manager's secure sharing feature for shared work accounts instead of emailing passwords. It allows you to revoke access instantly without changing the password.",
                },

                //  BACKUP EXAMPLES AND TIPS 
                ["backup"] = new()
                {
                    "Example: A photographer had all their client work encrypted by ransomware. Because they had an offline external hard drive backup from the previous week, they recovered all files without paying the ransom.\n\nTip: Follow the 3-2-1 rule: keep 3 copies of your data, on 2 different types of media (e.g. hard drive and cloud), with 1 copy stored completely offline or offsite.",
                    "Example: A small business stored backups on a network drive connected to the same network. When ransomware struck, it encrypted the backups along with all other files, leaving the business with nothing to restore from.\n\nTip: Your backup must be disconnected from your main network or it will also be encrypted by ransomware. Use external drives that are only connected during the backup process, then unplugged.",
                    "Example: A student's laptop was stolen the night before their final project was due. Because they had automatic cloud backups via OneDrive, they logged in from a borrowed computer and recovered everything within minutes.\n\nTip: Enable automatic cloud backup for your important files. Services like OneDrive, Google Drive, and iCloud run silently in the background and ensure you never lose work.",
                    "Example: A company tested their backup restoration process and discovered their backups had been silently failing for three months. They had no usable backup when they needed one.\n\nTip: Having a backup is not enough. Regularly test that you can actually restore from it. A backup you have never tested is a backup you cannot trust.",
                },

                //  CLOUD SECURITY EXAMPLES AND TIPS 
                ["cloud security"] = new()
                {
                    "Example: A developer accidentally pushed AWS access keys to a public GitHub repository. Within 7 minutes, automated bots found the keys and spun up thousands of cloud servers for cryptocurrency mining, costing the developer R80,000 in cloud charges.\n\nTip: Never store API keys, passwords, or credentials in code or public repositories. Use environment variables or secrets management tools instead.",
                    "Example: A company stored sensitive customer data in an AWS S3 bucket with public read permissions accidentally enabled. Millions of customer records were exposed for weeks before being discovered.\n\nTip: Regularly audit your cloud storage permissions. All cloud buckets should be private by default. Use your cloud provider's security scanning tools to detect misconfigurations.",
                    "Example: A Google Workspace account with no MFA was compromised through phishing. The attacker accessed years of emails, shared drives, and contacts belonging to the entire organisation.\n\nTip: Enable MFA on all cloud service accounts, especially those with access to shared data. Cloud accounts are a single point of failure for entire organisations.",
                    "Example: A company used the cloud provider's shared responsibility model incorrectly, assuming the provider secured their data. The provider secured the infrastructure, but the company was responsible for securing what they put in it.\n\nTip: Understand the shared responsibility model for your cloud provider. The provider secures the cloud infrastructure. You are responsible for securing your data, access controls, and configurations within it.",
                },

                //  DATA BREACH EXAMPLES AND TIPS 
                ["data breach"] = new()
                {
                    "Example: The 2017 Experian South Africa breach exposed the personal data of 24 million South Africans and 800,000 businesses, including ID numbers, addresses, and employment details, which were used for identity fraud.\n\nTip: Check if your email address has appeared in a known breach at haveibeenpwned.com. If it has, change that password everywhere it was used and enable 2FA on those accounts.",
                    "Example: A healthcare company suffered a breach because an employee reused their work email password on a personal shopping site that was later hacked. Attackers used the leaked credentials to access patient records.\n\nTip: Use completely unique passwords for work accounts. Never reuse your work email password anywhere else. A breach on any external site should never compromise your professional accounts.",
                    "Example: After the Checkers Xtra Savings breach, customers reported fraudulent transactions on accounts linked to their loyalty programme email addresses because they had reused passwords.\n\nTip: Sign up for breach notification services. Many banks and services also offer alerts when your account is accessed from a new device or location.",
                    "Example: A data breach at a South African telco exposed RICA registration data including ID numbers, addresses, and SIM details, enabling fraudsters to conduct SIM swaps without the victim's knowledge.\n\nTip: Place a fraud alert with the South African credit bureaus (TransUnion, Experian, Compuscan) if your ID number may have been exposed. This makes it harder for fraudsters to open accounts in your name.",
                },

                // GDPR AND POPIA EXAMPLES AND TIPS 
                ["gdpr"] = new()
                {
                    "Example: A South African e-commerce company continued to send marketing emails to customers who had requested removal from their mailing list. Under POPIA, this is a violation that can result in fines of up to R10 million.\n\nTip: Know your rights under POPIA. You can request that any South African organisation stop processing your personal information or delete it entirely.",
                    "Example: Under GDPR, Google was fined 50 million euros in France for failing to properly inform users how their data was being collected and used for advertising.\n\nTip: Read the privacy policies of services you use, especially free ones. If a service cannot clearly explain what data they collect and why, reconsider using it.",
                    "Example: A South African employee discovered their employer had shared their personal medical information with a third party without consent, violating POPIA. They submitted a complaint to the Information Regulator.\n\nTip: If a South African organisation misuses your personal data, you can report them to the Information Regulator at inforeg.org.za. This is your legal right under POPIA.",
                },

                //  CYBER ATTACK EXAMPLES AND TIPS 
                ["cyber attack"] = new()
                {
                    "Example: The City of Johannesburg was hit by a cyberattack in 2019 that took down its website, e-services portal, and billing systems. Residents could not pay for municipal services for days.\n\nTip: Diversify how you pay critical bills. Keep a record of account numbers and payment methods that do not rely on a single online portal in case of outages.",
                    "Example: Transnet, South Africa's port and freight rail operator, suffered a ransomware attack in 2021 that disrupted container terminal operations at major ports, causing supply chain delays across the country.\n\nTip: For individuals, this illustrates why backups and offline contingency plans matter. For businesses, it highlights the critical importance of incident response plans and offline backups.",
                    "Example: The South African National Space Agency (SANSA) website was defaced by hacktivists who replaced its homepage with political messaging, highlighting that even government institutions are targets.\n\nTip: Stay informed about major cyber incidents through reputable sources. Understanding real attacks helps you recognise similar tactics if they are ever used against you personally.",
                },

                //  FRAUD EXAMPLES AND TIPS 
                ["fraud"] = new ()
                {
                    "Example: A Business Email Compromise (BEC) attack targeted a South African property company. An attacker intercepted an email chain about a property sale and changed the bank account details in the final payment instruction. The buyer transferred R1.2 million to the fraudster.\n\nTip: Always verify payment account details by calling the recipient directly on a known number, especially for large transactions. Never rely solely on email for financial instructions.",
                    "Example: A fraudster posed as a SARS official and convinced a small business owner that they owed back taxes. Under threat of legal action, the owner paid R45,000 into a fraudulent account.\n\nTip: SARS communicates through official letters and eFiling. If someone calls demanding immediate tax payment, hang up and call the SARS contact centre at 0800 00 7277 to verify.",
                    "Example: Invoice fraud targeted a company's accounts payable department. A fraudster sent a convincing email from a domain one letter different from a real supplier, requesting payment to a new bank account.\n\nTip: Implement a call-back verification process for any supplier requesting changes to payment details. No legitimate supplier will object to you verifying their new banking details by phone.",
                },

                //  ZERO TRUST EXAMPLES AND TIPS 
                ["zero trust"] = new()
                {
                    "Example: A hospital implemented Zero Trust architecture after a breach. Even though an attacker obtained a doctor's credentials through phishing, they could only access the single system that doctor was authorised to use, preventing a widespread data breach.\n\nTip: Apply the principle of least privilege to all accounts. Every user should only have access to the specific resources they need for their role, nothing more.",
                    "Example: A financial services company using Zero Trust detected unusual access patterns when an employee's account tried to access systems outside their normal work hours and geographic location. The session was automatically terminated and IT was alerted.\n\nTip: Enable login notifications and anomaly alerts on your important accounts. Unusual access patterns are often the first sign that credentials have been compromised.",
                    "Example: Traditional network security assumed anything inside the office network was safe. When an employee's infected laptop connected to the office WiFi, the malware spread freely across the internal network. Zero Trust would have contained it.\n\nTip: Even on trusted networks like home or office WiFi, behave as if the network is untrusted. Use encrypted connections, keep devices updated, and do not assume internal networks are safe.",
                },

                //  SOFTWARE UPDATE EXAMPLES AND TIPS 
                ["software update"] = new()
                {
                    "Example: The WannaCry ransomware (2017) exploited a Windows vulnerability called EternalBlue. Microsoft had released a patch two months earlier but hundreds of thousands of unpatched machines worldwide were still infected.\n\nTip: Enable automatic updates for your operating system. The time between a patch release and active exploitation can be as short as 24 hours.",
                    "Example: A South African logistics company ignored browser update notifications for six months. An attacker exploited a known vulnerability in their outdated browser to install ransomware through a malicious advertisement on a news website.\n\nTip: Keep all software updated, not just your operating system. Browsers, PDF readers, and office applications are common attack vectors when left outdated.",
                    "Example: A vulnerability in an outdated version of WordPress allowed attackers to deface over 1.5 million websites in a single campaign. All site owners running the patched version were unaffected.\n\nTip: If you run a website or any internet-facing service, set up automatic updates and regularly audit your software versions. Outdated server software is one of the most exploited attack surfaces.",
                    "Example: A user postponed a phone software update for three weeks because it was inconvenient. During that time their device was compromised through a vulnerability that the update would have patched.\n\nTip: Install updates as soon as they are available. Schedule them for a convenient time such as overnight, but do not delay indefinitely. Every day without a patch is a day of unnecessary exposure.",
                },
            };

private static Dictionary<string, string> BuildSentimentResponses() =>
    new(StringComparer.OrdinalIgnoreCase)
    {
        ["worried"] = "It's understandable to feel worried — but knowledge is your shield! Let's tackle this together.",
        ["frustrated"] = "Cybersecurity can feel complex. Let's break it down step by step.",
        ["curious"] = "Curiosity is the best security tool! Ask me anything.",
        ["positive"] = "Great attitude! Keep that energy — you're doing great.",
    };
    }
}