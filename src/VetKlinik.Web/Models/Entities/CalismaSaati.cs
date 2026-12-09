using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.Entities;

/// <summary>Kliniğin haftanın bir günündeki çalışma saatleri.</summary>
public class CalismaSaati
{
    public int Id { get; set; }

    public int KlinikId { get; set; }
    public Klinik? Klinik { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Açılış")]
    public TimeOnly Acilis { get; set; }

    [Display(Name = "Kapanış")]
    public TimeOnly Kapanis { get; set; }
}
