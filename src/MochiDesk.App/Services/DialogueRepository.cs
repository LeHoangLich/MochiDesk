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
/// Local Vietnamese dialogue repository with 3 tease levels (15 lines each),
/// session-completion congratulations, and anti-repeat selection.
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
                "Làm thêm 15 phút nữa thôi là tới giờ nghỉ xịn rồi nè.",
                "Hít thở sâu một cái rồi mình quay lại hoàn thành mục tiêu nhé.",
                "Mochi tin bạn làm xong việc này nhanh thôi, cố lên chút nữa nè.",
                "Tạm gác tab giải trí sang một bên, xong việc rồi xem cho đã ha.",
                "Mỗi phút tập trung bây giờ là tối nay được nghỉ sớm hơn đó.",
                "Nhắc nhẹ nhàng: mục tiêu phiên vẫn đang chờ bạn quay lại nè.",
                "Đừng để việc nhỏ làm mình quên mất đầu việc quan trọng nha.",
                "Quay lại làm nốt đoạn này đi, Mochi ngồi cổ vũ bên cạnh bạn nè.",
                "Uống ngụm nước rồi mình tiếp tục nhịp làm việc nha bạn.",
                "Chỉ cần mở lại cửa sổ công việc là coi như thắng 50% rồi đó.",
                "Chậm mà chắc, mình quay lại hoàn thiện nốt phần đang dở nha."
            ],
            [TeaseLevel.Friendly] =
            [
                "Ủa alo, nãy bảo làm xong báo cáo rồi mới lướt mà ta?",
                "Mochi thấy bạn đi hơi xa khỏi deadline rồi đó bạn thân ơi.",
                "Lướt thêm 2 phút nữa là thành nửa tiếng hồi nào không hay á.",
                "Tab công việc bên kia đang khóc thầm vì bị bỏ rơi kìa!",
                "Chốt kèo quay lại làm nốt 10 phút đi, Mochi cổ vũ cho.",
                "Ê bạn ơi, nãy ai hứa 'chỉ xem 1 cái rồi quay lại' vậy?",
                "Mochi đếm tới 3 là quay về tab làm việc nha: 1... 2... 2 rưỡi...",
                "Cái tab giải trí này không tự hoàn thành KPI giùm mình đâu nha.",
                "Bị cuốn theo thuật toán rồi đúng không? Quay xe kịp lúc nè bạn!",
                "Nãy khí thế lắm mà, sao giờ lại ngồi lướt tỉnh bơ thế kia?",
                "Cho bạn 10 giây nữa để bấm chuyển lại cửa sổ công việc đó nha.",
                "Làm xong mục tiêu đi rồi tối nay lướt bù không ai cản luôn.",
                "Mochi thấy cái nút quay lại công việc đang vẫy tay gọi bạn kìa.",
                "Đừng để 5 giờ chiều mới cuống cuồng chạy deadline nha bạn hiền.",
                "Thôi đóng nhẹ tab này lại, mình làm tiếp cho kịp tiến độ nè."
            ],
            [TeaseLevel.Spicy] =
            [
                "Á à, lại bảo đang 'tìm tài liệu' trên đây nữa đi!",
                "Deadline đang gõ cửa cành cạch mà bạn vẫn ngồi hóng chuyện tỉnh bơ vậy?",
                "Mochi lấy sẵn bắp rang bơ ngồi xem bạn trốn việc tới mấy giờ nè.",
                "Lương tháng này có tính thêm phụ cấp lướt mạng không mà chăm thế?",
                "Tạm biệt sự tập trung, hẹn gặp lại bạn vào 5 giờ chiều tăng ca nha!",
                "Chúc mừng bạn vừa đạt huy chương vàng bộ môn 'lạc trôi khỏi mục tiêu'.",
                "Sếp mà thấy màn hình này chắc Mochi cũng không cứu nổi bạn đâu.",
                "Ủa, bật phiên tập trung cho có phong thủy thôi hả bạn ơi?",
                "Mochi tính mở bảng đếm giờ trốn việc giùm bạn luôn được chưa?",
                "Click một cái vào tab này là bay luôn 20 phút cuộc đời đó nha.",
                "Cứ lướt tiếp đi, tối nay đừng hỏi vì sao chưa được về sớm nhé!",
                "Mục tiêu phiên đang nhìn bạn với ánh mắt đầy thất vọng luôn á.",
                "Trình độ trì hoãn đạt cảnh giới thượng thừa rồi đó bạn tôi ơi.",
                "Định đợi nước tới chân mới nhảy hay đợi nước ngập tới cổ luôn?",
                "Thôi bớt diễn đi, quay lại làm việc ngay trước khi Mochi dỗi thật!"
            ]
        };

    private static readonly string[] SessionCompletedLines =
    [
        "Xuất sắc! Bạn đã hoàn thành trọn vẹn phiên \"{0}\". Nghỉ tay uống nước nha!",
        "Quá đỉnh! Mục tiêu \"{0}\" đã xong gọn gàng. Mochi tự hào về bạn ghê!",
        "Ting ting! Hết giờ tập trung cho \"{0}\" rồi, tự thưởng một quãng nghỉ ngắn nhé.",
        "Hoàn thành phiên \"{0}\"! Giữ vững phong độ này tới cuối ngày nha bạn.",
        "Tuyệt vời! Bạn đã cán đích phiên \"{0}\" mà không bỏ cuộc giữa chừng."
    ];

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

    public static int GetLineCount(TeaseLevel level) =>
        LinesByLevel.TryGetValue(level, out string[]? lines) ? lines.Length : 0;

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

    public string GetSessionCompletedLine(string? goal)
    {
        string safeGoal = string.IsNullOrWhiteSpace(goal) ? "Tập trung làm việc" : goal.Trim();
        lock (_syncRoot)
        {
            string template = SessionCompletedLines[_random.Next(SessionCompletedLines.Length)];
            return string.Format(template, safeGoal);
        }
    }
}
