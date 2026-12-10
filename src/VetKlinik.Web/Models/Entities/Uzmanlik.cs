using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.Entities;

/// <summary>Hekim uzmanlık alanı (küçük hayvan, egzotik hayvan, cerrahi, dermatoloji...).</summary>
public class Uzmanlik
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "Uzmanlık adı {2}-{1} karakter olmalıdır.")]
    [Display(Name = "Uzmanlık")]
    public string Ad { get; set; } = string.Empty;

    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
