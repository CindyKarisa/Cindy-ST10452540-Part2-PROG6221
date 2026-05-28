using CyberSecurityChatBot.Engine;
using CyberSecurityChatBot.Engine.CyberSecurityChatBot.Engine;
using System;
using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace CyberSecurityChatBot
{
    public partial class MainWindow : Window
    {
        private ChatBotEngine _bot;
        private SpeechSynthesizer _speaker;

        public MainWindow()
        {
            InitializeComponent();
            _bot = new ChatBotEngine();
            InitializeSpeech();
            SetupUI();
        }

        private void InitializeSpeech()
        {
            try
            {
                _speaker = new SpeechSynthesizer { Volume = 100, Rate = 0 };
                // Play greeting
                _speaker.SpeakAsync("Hi, my name is Cyborg, your cybersecurity awareness bot!");
            }
            catch
            {
                AppendToChat("[Voice unavailable - continuing with text]", Colors.Gray);
            }
        }

        private void SetupUI()
        {
            // Set ASCII Art from Part 1
            lblAscii.Text = @"
    ════════════════════════════════════════════╗
    ║  ██████╗██╗   ██╗██████╗ ███████╗██████╗   ║
    ║ ██╔════╝██║   ██║██╔══██╗██╔════╝██╔══██╗  ║
    ║ ██║     ██║   ██║██████╔╝█████╗  ██████╔╝  ║
    ║ ██║     ██║   ██║██══██╗██╔══╝  ██══██╗  ║
    ║ ██████╗╚██████╔╝██║  ██║███████╗██║  ██║  ║
    ║  ╚═════╝ ╚═════╝ ╚═╝  ╚═╝╚══════╝╚═╝  ╚═╝  ║
    ════════════════════════════════════════════╣
      [CYBERSECURITY AWARENESS BOT]             ║
    ║  Powered by Cyborg v2.0                    ║
      🔒 Stay Vigilant • Stay Secure 🔒         ║
    ╚════════════════════════════════════════════╝";

            AppendToChat("🤖 Cyborg: Welcome! Type your name to start.", Colors.DodgerBlue);
            AppendToChat("💡 Try: 'password safety', 'phishing tips', or 'privacy'", Colors.Gray);
        }

        private void btnSend_Click(object sender, RoutedEventArgs e) => SendMessage();

        private void txtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                SendMessage();
                e.Handled = true;
            }
        }

        private void SendMessage()
        {
            string userInput = txtInput.Text.Trim();
            if (string.IsNullOrEmpty(userInput)) return;

            // Clear input field immediately
            txtInput.Clear();

            // Display user message
            AppendToChat($"👤 You: {userInput}", Colors.White);

            // Process through bot engine
            string response = _bot.ProcessInput(userInput);

            // Determine color based on sentiment
            Color responseColor = _bot.Sentiment.Detect(userInput) switch
            {
                "worried" => Colors.DarkOrange,
                "frustrated" => Colors.Crimson,
                "curious" => Colors.ForestGreen,
                _ => Colors.DodgerBlue
            };

            // Display bot response
            AppendToChat($"🤖 Cyborg: {response}", responseColor);

            // Optional: Speak short responses to avoid UI blocking
            if (_speaker != null && response.Length < 200)
            {
                try { _speaker.SpeakAsync(response); } catch { }
            }
        }

        private void AppendToChat(string text, Color color)
        {
            // Ensure we're on the UI thread (thread-safe for WPF)
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => AppendToChat(text, color));
                return;
            }

            // Create formatted paragraph with specified color
            Paragraph para = new Paragraph(new Run(text))
            {
                Foreground = new SolidColorBrush(color),
                Margin = new Thickness(0, 4, 0, 4)
            };

            rtbChat.Document.Blocks.Add(para);
            rtbChat.ScrollToEnd();
        }

        protected override void OnClosed(EventArgs e)
        {
            _speaker?.Dispose();
            base.OnClosed(e);
        }
    }
}