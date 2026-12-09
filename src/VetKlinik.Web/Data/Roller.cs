namespace VetKlinik.Web.Data;

/// <summary>Sistemdeki roller. [Authorize(Roles = ...)] içinde sabit olarak kullanılır.</summary>
public static class Roller
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";

    public static readonly string[] Tumu = { Admin, Veteriner, Uye };
}
