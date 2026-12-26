namespace MochiDesk.App.Services;

/// <summary>
/// Tone level for Vietnamese ambient reminders.
/// </summary>
public enum TeaseLevel
{
    Gentle,
    Friendly,
    Spicy
}

/// <summary>
/// Local Vietnamese dialogue repository with 3 tease levels and anti-repeat selection.
/// </summary>
public sealed class DialogueRepository
{
    private static readonly IReadOnlyDictionary<TeaseLevel, string[]> LinesByLevel =
        new Dictionary<TeaseLevel, string[]>
        {
            [TeaseLevel.Gentle] =
            [
                "Mình nghỉ mắt chút rồi quay lại việc chính nha bạn ơi.",
                "Nước còn đầy ly nè, xong nốt task này rồi lướt tiếp nhé.",
                "Mochi vẫn đang ngồi đây đợi bạn quay lại làm việc cùng đó.",
                "Chút xao nhãng thôi, mình kéo nhẹ sự tập trung về lại nha.",
                "Làm thêm 15 phút nữa thôi là tới giờ nghỉ xịn rồi nè."
            ],
            [TeaseLevel.Friendly] =
            [
                "Ủa alo, nãy bảo làm xong báo cáo rồi mới lướt mà ta?",
                "Mochi thấy bạn đi hơi xa khỏi deadline rồi đó bạn thân ơi.",
                "Lướt thêm 2 phút nữa là thành nửa tiếng hồi nào không hay á.",
                "Tab công việc bên kia đang khóc thầm vì bị bỏ rơi kìa!",
                "Chốt kèo quay lại làm nốt 10 phút đi, Mochi cổ vũ cho."
            ],
            [TeaseLevel.Spicy] =
            [
                "Á à, lại bảo đang 'tìm tài liệu' trên đây nữa đi!",
                "Deadline đang gõ cửa cành cạch mà bạn vẫn ngồi hóng chuyện tỉnh bơ vậy?",
                "Mochi lấy sẵn bắp rang bơ ngồi xem bạn trốn việc tới mấy giờ nè.",
                "Lương tháng này có tính thêm phụ cấp lướt mạng không mà chăm thế?",
                "Tạm biệt sự tập trung, hẹn gặp lại bạn vào 5 giờ chiều tăng ca nha!"
            ]
        };

    private readonly Random _random;
    private readonly object _syncRoot = new();
    private string? _lastLine;

    public DialogueRepository(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    public TeaseLevel CurrentLevel { get; set; } = TeaseLevel.Friendly;

    public static string GetDisplayName(TeaseLevel level) => level switch
    {
        TeaseLevel.Gentle => "Hiền lành",
        TeaseLevel.Friendly => "Bạn thân nhắc bài",
        TeaseLevel.Spicy => "Cà khịa mặn",
        _ => "Bạn thân nhắc bài"
    };

    public string GetNextDistractionLine(TeaseLevel? overrideLevel = null)
    {
        TeaseLevel level = overrideLevel ?? CurrentLevel;
        string[] candidates = LinesByLevel.TryGetValue(level, out string[]? lines)
            ? lines
            : LinesByLevel[TeaseLevel.Friendly];

        lock (_syncRoot)
        {
            if (candidates.Length == 1)
            {
                _lastLine = candidates[0];
                return _lastLine;
            }

            string selected;
            int attempts = 0;
            do
            {
                selected = candidates[_random.Next(candidates.Length)];
                attempts++;
            }
            while (string.Equals(selected, _lastLine, StringComparison.Ordinal) && attempts < 6);

            _lastLine = selected;
            return selected;
        }
    }
}
