using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<CalismaSaati> CalismaSaatleri => Set<CalismaSaati>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<Uzmanlik> Uzmanliklar => Set<Uzmanlik>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<Musaitlik> Musaitlikler => Set<Musaitlik>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<CalismaSaati>()
            .HasOne(c => c.Klinik).WithMany(k => k.CalismaSaatleri)
            .HasForeignKey(c => c.KlinikId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<CalismaSaati>().HasIndex(c => new { c.KlinikId, c.Gun }).IsUnique();

        builder.Entity<Hizmet>()
            .HasOne(h => h.Klinik).WithMany(k => k.Hizmetler)
            .HasForeignKey(h => h.KlinikId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Veteriner>()
            .HasOne(v => v.Klinik).WithMany(k => k.Veterinerler)
            .HasForeignKey(v => v.KlinikId).OnDelete(DeleteBehavior.Restrict);

        // Bir Identity kullanıcısı en fazla bir hekim kaydına bağlanabilir.
        builder.Entity<Veteriner>()
            .HasOne(v => v.Kullanici).WithOne(u => u.Veteriner)
            .HasForeignKey<Veteriner>(v => v.KullaniciId).OnDelete(DeleteBehavior.SetNull);

        // Çoka-çok ilişkiler: hekim uzmanlıkları ve hekimin verebildiği hizmetler.
        builder.Entity<Veteriner>()
            .HasMany(v => v.Uzmanliklar).WithMany(u => u.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerUzmanliklari"));
        builder.Entity<Veteriner>()
            .HasMany(v => v.Hizmetler).WithMany(h => h.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerHizmetleri"));

        builder.Entity<Musaitlik>()
            .HasOne(m => m.Veteriner).WithMany(v => v.Musaitlikler)
            .HasForeignKey(m => m.VeterinerId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<EvcilHayvan>()
            .HasOne(e => e.Sahip).WithMany(u => u.EvcilHayvanlar)
            .HasForeignKey(e => e.SahipId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<AsiKaydi>()
            .HasOne(a => a.EvcilHayvan).WithMany(e => e.AsiKayitlari)
            .HasForeignKey(a => a.EvcilHayvanId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Randevu>(r =>
        {
            // Randevusu olan hayvan silinemez; muayene geçmişi ve ciro raporu korunur.
            r.HasOne(x => x.EvcilHayvan).WithMany(e => e.Randevular)
                .HasForeignKey(x => x.EvcilHayvanId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Veteriner).WithMany(v => v.Randevular)
                .HasForeignKey(x => x.VeterinerId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Hizmet).WithMany()
                .HasForeignKey(x => x.HizmetId).OnDelete(DeleteBehavior.Restrict);
            r.HasIndex(x => new { x.VeterinerId, x.Baslangic });
            r.Property(x => x.Durum).HasConversion<string>().HasMaxLength(20);
        });

        // Aynı isimde kayıt engellenir. Bir üyenin iki hayvanı aynı adı taşıyamaz (MCP araçları hayvanı adıyla bulur).
        builder.Entity<Uzmanlik>().HasIndex(u => u.Ad).IsUnique();
        builder.Entity<Hizmet>().HasIndex(h => new { h.KlinikId, h.Ad }).IsUnique();
        builder.Entity<EvcilHayvan>().HasIndex(e => new { e.SahipId, e.Ad }).IsUnique();
    }
}
