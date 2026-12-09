using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Web.Models.Entities;

/// <summary>
/// Sistemin kullanıcısı. Admin, Veteriner ve Üye (hayvan sahibi) rolleri bu sınıfı kullanır.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)]
    public string AdSoyad { get; set; } = string.Empty;

    public DateTime KayitTarihi { get; set; } = DateTime.Now;

    /// <summary>Üyenin sahip olduğu evcil hayvanlar.</summary>
    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>();

    /// <summary>Kullanıcı bir veteriner hesabıysa bağlı olduğu hekim kaydı.</summary>
    public Veteriner? Veteriner { get; set; }
}
