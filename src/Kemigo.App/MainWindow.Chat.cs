using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Kemigo.Core;

namespace Kemigo.App;

public partial class MainWindow
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    private readonly AppSettings _settings;
    private readonly List<ChatMessage> _history = [];
    private CancellationTokenSource? _answering;

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        var text = Question.Text.Trim();
        if (text == "" || _answering is not null) return;

        if (HelpMode.IsChecked == true) { await HelpWithExcel(text); return; }

        // Có bài sẵn thì dạy luôn trên máy: nhanh hơn và không tốn hạn mức AI.
        if (LessonMatcher.Find(text, _lessons) is { } lesson)
        {
            Question.Clear();
            AddBubble(text, mine: true);
            AddBubble($"Mình có sẵn bài \"{lesson.Title}\". Bạn làm theo hướng dẫn bên dưới nhé.", mine: false);
            Start(lesson);
            return;
        }
        if (!IsConnected(out var gateway) && (!Connect() || !IsConnected(out gateway))) return;

        if (SensitiveData.Find(text) is { Count: > 0 } risky && !Dialogs.Confirm("Có thông tin riêng tư",
            $"Câu hỏi này có vẻ chứa {string.Join(", ", risky)}. Bạn nên xóa phần đó trước khi gửi cho AI.", text, "Vẫn gửi", "Để tôi sửa")) return;

        Question.Clear();
        AddBubble(text, mine: true);
        _history.Add(new("user", text));
        await Answer(gateway);
    }

    private async Task Answer(Uri gateway)
    {
        var cancel = _answering = new CancellationTokenSource();
        var history = _history;
        var turns = _history.Count;
        var bubble = AddBubble("Đang suy nghĩ…", mine: false);
        var answer = "";
        SetAnswering(true);
        try
        {
            await foreach (var chunk in new ChatClient(Http, gateway, _settings.Token).Ask(history, cancel.Token))
            {
                if (chunk.RemainingVnd is { } left) Quota.Text = $"Hạn mức AI còn lại tháng này: {left:N0}đ";
                if (chunk.Text is null) continue;
                bubble.Text = answer += chunk.Text;
                Scroller.ScrollToEnd();
            }
        }
        catch (OperationCanceledException) { bubble.Text = answer == "" ? "(Đã dừng)" : answer + "\n(Đã dừng)"; }
        catch (ChatException ex) { bubble.Text = answer == "" ? ex.Message : $"{answer}\n\n({ex.Message})"; }
        finally
        {
            // Người dùng có thể đã mở hội thoại mới trong lúc chờ.
            if (_answering == cancel)
            {
                _answering = null;
                SetAnswering(false);
                if (answer != "") _history.Add(new("assistant", answer));
                else _history.RemoveAt(turns - 1);
            }
        }
    }

    private bool IsConnected(out Uri gateway) => ChatClient.TryParseGateway(_settings.GatewayUrl, out gateway) && _settings.Token != "";

    /// <summary>Hỏi thông tin kết nối và nói rõ dữ liệu sẽ đi đâu trước khi gửi gì.</summary>
    internal bool Connect()
    {
        var url = new TextBox { Text = _settings.GatewayUrl == "" ? "https://" : _settings.GatewayUrl };
        var token = new PasswordBox { Password = _settings.Token };
        while (Dialogs.Ask("Kết nối AI",
            "Câu hỏi bạn gõ sẽ được gửi tới máy chủ Kemigo và nhà cung cấp AI ở nước ngoài để trả lời. " +
            "Kemigo không tự gửi màn hình hay file của bạn; khi cần một phần bảng Excel, Kemigo sẽ cho bạn xem và hỏi trước. Đừng gõ mật khẩu, mã OTP hoặc số thẻ.\n\n" +
            "Nếu đồng ý, bạn nhập địa chỉ máy chủ và mã truy cập:", Detach(url), Detach(token)))
        {
            if (!ChatClient.TryParseGateway(url.Text, out _)) MessageBox.Show("Địa chỉ cần bắt đầu bằng https://", "Kemigo");
            else if (token.Password.Trim() == "") MessageBox.Show("Bạn chưa nhập mã truy cập.", "Kemigo");
            else
            {
                (_settings.GatewayUrl, _settings.Token) = (url.Text.Trim(), token.Password.Trim());
                _settings.Save();
                return true;
            }
        }
        return false;
    }

    // Ô nhập được dùng lại khi hộp thoại mở lần nữa, nên phải gỡ khỏi hộp thoại cũ.
    private static Control Detach(Control control)
    {
        (control.Parent as Panel)?.Children.Remove(control);
        return control;
    }

    private void OnModeChanged(object sender, RoutedEventArgs e)
    {
        if (HelpExamples is null) return; // đang dựng cửa sổ
        var help = HelpMode.IsChecked == true;
        HelpExamples.Visibility = help ? Visibility.Visible : Visibility.Collapsed;
        LessonsTitle.Visibility = LessonButtons.Visibility = help ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnStopAnswer(object sender, RoutedEventArgs e) => _answering?.Cancel();
    private void OnNewChat(object sender, RoutedEventArgs e) => ResetChat();

    private void ResetChat()
    {
        _answering?.Cancel();
        _answering = null;
        SetAnswering(false);
        _history.Clear();
        Messages.Children.Clear();
        CloseHelp();
        AddBubble($"Chào bạn! Mình là {_settings.Name}. Bạn cứ hỏi bằng tiếng Việt bình thường, hoặc chọn một bài học Excel bên dưới.", mine: false);
    }

    private void SetAnswering(bool on)
    {
        SendButton.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        StopButton.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>TextBox chỉ đọc thay vì TextBlock, để người dùng bôi đen và copy được.</summary>
    private TextBox AddBubble(string text, bool mine)
    {
        var box = new TextBox
        {
            Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            BorderThickness = new(0), Background = Brushes.Transparent, IsTabStop = false,
        };
        Messages.Children.Add(new Border
        {
            Child = box, Padding = new(10, 8, 10, 8), CornerRadius = new(10),
            Margin = mine ? new(48, 0, 4, 8) : new(0, 0, 48, 8),
            HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Background = mine ? new SolidColorBrush(Color.FromRgb(0xFF, 0xE3, 0xBF)) : Brushes.White,
        });
        Scroller.ScrollToEnd();
        return box;
    }
}
