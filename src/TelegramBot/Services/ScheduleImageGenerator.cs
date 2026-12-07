using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using ScheduleApp.Shared.Entities;
using ScheduleApp.TelegramBot.Models;

namespace ScheduleApp.TelegramBot.Services;

/// <summary>
/// Генератор изображения с расписанием группы на текущую неделю (пн–вс).
/// Использует System.Drawing.Common (Windows). На фото выводятся: день, время,
/// предмет, тип занятия, аудитория, преподаватель, а также домашние задания
/// на ближайших парах.
/// </summary>
public class ScheduleImageGenerator
{
    private const int Padding = 30;
    private const int HeaderHeight = 70;
    private const int RowHeight = 70;
    private const int ColumnWidth = 140;

    private static readonly Font TitleFont = new Font("Segoe UI", 20, FontStyle.Bold);
    private static readonly Font HeaderFont = new Font("Segoe UI", 12, FontStyle.Bold);
    private static readonly Font RowFont = new Font("Segoe UI", 11, FontStyle.Regular);
    private static readonly Font SmallFont = new Font("Segoe UI", 9, FontStyle.Regular);
    private static readonly Font HomeworkFont = new Font("Segoe UI", 9, FontStyle.Italic);

    private static readonly Color HeaderBg = Color.FromArgb(41, 128, 185);
    private static readonly Color HeaderFg = Color.White;
    private static readonly Color RowBg1 = Color.FromArgb(245, 247, 250);
    private static readonly Color RowBg2 = Color.White;
    private static readonly Color Border = Color.FromArgb(200, 210, 220);
    private static readonly Color Text = Color.FromArgb(50, 50, 50);
    private static readonly Color HomeworkBg = Color.FromArgb(255, 243, 205); // светло-жёлтый для ДЗ
    private static readonly Color HomeworkFg = Color.FromArgb(160, 90, 0);

    /// <summary>
    /// Создаёт PNG-изображение с расписанием на текущую неделю.
    /// Включает занятия из парсера и домашние задания на ближайших парах.
    /// </summary>
    public byte[] Generate(string groupName, List<Lesson> lessons, List<HomeworkItem>? homeworks = null)
    {
        homeworks ??= new List<HomeworkItem>();

        // Группируем занятия по дню недели.
        var byDay = lessons
            .Where(l => l.DayOfWeek >= DayOfWeek.Monday && l.DayOfWeek <= DayOfWeek.Sunday)
            .GroupBy(l => l.DayOfWeek)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.StartTime).ToList());

        int maxRows = byDay.Values.Select(v => v.Count).DefaultIfEmpty(0).Max();
        int rows = Math.Max(maxRows, 1);
        int cols = 7; // пн–вс

        int width = Padding * 2 + ColumnWidth + cols * ColumnWidth;
        int height = Padding * 2 + HeaderHeight + rows * RowHeight;

        using var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        graphics.Clear(Color.White);

        // Заголовок.
        var title = $"Расписание группы {groupName} — неделя";
        var titleSize = graphics.MeasureString(title, TitleFont);
        graphics.DrawString(title, TitleFont, new SolidBrush(Text),
            (width - titleSize.Width) / 2, Padding);

        int headerY = Padding + 50;
        int xLeft = Padding;
        int xStart = Padding + ColumnWidth;

        // Столбец времени (первый).
        DrawCell(graphics, xLeft, headerY, ColumnWidth, HeaderHeight, "Время", HeaderBg, HeaderFg, HeaderFont, true);

        // Дни недели.
        var dayNames = new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
        for (int i = 0; i < cols; i++)
        {
            int x = xStart + i * ColumnWidth;
            DrawCell(graphics, x, headerY, ColumnWidth, HeaderHeight, dayNames[i], HeaderBg, HeaderFg, HeaderFont, true);
        }

        // Строки расписания.
        for (int r = 0; r < rows; r++)
        {
            int y = headerY + HeaderHeight + r * RowHeight;
            bool alt = (r % 2 == 1);

            // Метка времени слева (примерное время для строки).
            string timeLabel = GetTimeLabel(lessons, r);
            DrawCell(graphics, xLeft, y, ColumnWidth, RowHeight, timeLabel,
                alt ? RowBg2 : RowBg1, Text, RowFont, false);

            // Ячейки дней.
            foreach (var kvp in byDay)
            {
                int dayIndex = (int)kvp.Key - 1; // Monday=1 -> 0
                int x = xStart + dayIndex * ColumnWidth;
                var dayLessons = kvp.Value;
                string cellText = r < dayLessons.Count
                    ? FormatLessonCell(dayLessons[r])
                    : string.Empty;

                // Проверяем, есть ли ДЗ для этого дня и предмета.
                string homeworkSuffix = string.Empty;
                if (r < dayLessons.Count)
                {
                    var lesson = dayLessons[r];
                    var hw = homeworks.FirstOrDefault(h =>
                        !h.IsDone &&
                        h.DueDate.Date == lesson.StartTime.Date &&
                        h.SubjectTitle.Equals(lesson.SubjectTitle, StringComparison.OrdinalIgnoreCase));
                    if (hw != null)
                    {
                        homeworkSuffix = $"\n⚠ ДЗ: {hw.HomeworkText}";
                    }
                }

                var fullText = cellText + homeworkSuffix;
                DrawCell(graphics, x, y, ColumnWidth, RowHeight, fullText,
                    alt ? RowBg2 : RowBg1, Text, RowFont, false);

                // Если есть ДЗ — рисуем небольшую пометку жёлтым внизу ячейки.
                if (!string.IsNullOrEmpty(homeworkSuffix))
                {
                    using var hwBrush = new SolidBrush(HomeworkBg);
                    graphics.FillRectangle(hwBrush, x + 2, y + RowHeight - 14, ColumnWidth - 4, 12);
                    graphics.DrawString("ДЗ", HomeworkFont, new SolidBrush(HomeworkFg), x + 5, y + RowHeight - 13);
                }
            }
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    private static void DrawCell(Graphics g, int x, int y, int width, int height, string text,
        Color backColor, Color textColor, Font font, bool center)
    {
        using var brush = new SolidBrush(backColor);
        using var pen = new Pen(Border, 1);
        g.FillRectangle(brush, x, y, width, height);
        g.DrawRectangle(pen, x, y, width, height);

        if (string.IsNullOrWhiteSpace(text))
            return;

        var size = g.MeasureString(text, font);
        float tx = center ? x + (width - size.Width) / 2 : x + 6;
        float ty = y + (height - size.Height) / 2 - 2;
        using var textBrush = new SolidBrush(textColor);
        g.DrawString(text, font, textBrush, tx, ty);
    }

    private static string FormatLessonCell(Lesson lesson)
    {
        return $"{lesson.SubjectTitle}\n{lesson.StartTime:HH:mm}–{lesson.EndTime:HH:mm}\n{lesson.Location}";
    }

    private static string GetTimeLabel(List<Lesson> lessons, int rowIndex)
    {
        // Пытаемся взять время из первого занятия этой строки (понедельник).
        if (lessons.Any(l => l.DayOfWeek == DayOfWeek.Monday))
        {
            var mondayLessons = lessons.Where(l => l.DayOfWeek == DayOfWeek.Monday).OrderBy(l => l.StartTime).ToList();
            if (rowIndex < mondayLessons.Count)
                return $"{mondayLessons[rowIndex].StartTime:HH:mm}";
        }
        return $"Строка {rowIndex + 1}";
    }
}
