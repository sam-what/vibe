using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ScheduleApp.Shared.Entities;

/// <summary>
/// Заметка по предмету. Пользователь может добавлять/редактировать текстовые заметки
/// к любому предмету расписания.
/// </summary>
[Table("SubjectNotes")]
public class SubjectNote
{
    [Key]
    public int Id { get; set; }

    /// <summary>Уникальный идентификатор предмета.</summary>
    [Required]
    [MaxLength(200)]
    public string SubjectUid { get; set; } = string.Empty;

    /// <summary>Название предмета (для отображения).</summary>
    [Required]
    [MaxLength(200)]
    public string SubjectTitle { get; set; } = string.Empty;

    /// <summary>Текст заметки.</summary>
    [Required]
    public string NoteText { get; set; } = string.Empty;

    /// <summary>Дата последнего обновления заметки (UTC).</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
