using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Models.ViewModels;

public class AnasayfaViewModel
{
    public List<Klinik> Klinikler { get; set; } = new();
    public List<Hizmet> Hizmetler { get; set; } = new();
    public List<Veteriner> Veterinerler { get; set; } = new();
}

public class AdminPanelViewModel
{
    public int KlinikSayisi { get; set; }
    public int HizmetSayisi { get; set; }
    public int VeterinerSayisi { get; set; }
    public int UyeSayisi { get; set; }
    public int EvcilHayvanSayisi { get; set; }
    public int BekleyenRandevuSayisi { get; set; }
    public int BugunkuRandevuSayisi { get; set; }
}
