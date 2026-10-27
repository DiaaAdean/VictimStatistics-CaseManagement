using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Models;

namespace VictimStatistics.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        { }
            public DbSet<Victim> Victims { get; set; }
        public DbSet<Martyr> Martyrs { get; set; }
        public DbSet<Prisoner> Prisoners { get; set; }
        public DbSet<Missing> Missings { get; set; }
        public DbSet<FamilySpouse> Spouses { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // TPT
            modelBuilder.Entity<Victim>().UseTptMappingStrategy();

            // Enums conversion (خليه لحاله)
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    var type = property.ClrType;
                    if (type.IsEnum || (Nullable.GetUnderlyingType(type)?.IsEnum ?? false))
                    {
                        property.SetValueConverter(
                            (Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter)
                            Activator.CreateInstance(
                                typeof(Microsoft.EntityFrameworkCore.Storage.ValueConversion.EnumToStringConverter<>)
                                .MakeGenericType(Nullable.GetUnderlyingType(type) ?? type)
                            )
                        );
                    }
                }
            }

            // العلاقات (برا اللوب ❗)
            modelBuilder.Entity<Martyr>()
                .HasOne<Victim>()
                .WithOne()
                .HasForeignKey<Martyr>(x => x.VictimId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Missing>()
                .HasOne<Victim>()
                .WithOne()
                .HasForeignKey<Missing>(x => x.VictimId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Prisoner>()
                .HasOne<Victim>()
                .WithOne()
                .HasForeignKey<Prisoner>(x => x.VictimId)
                .OnDelete(DeleteBehavior.NoAction);

            // الجداول
            modelBuilder.Entity<Victim>().ToTable("Victims");
            modelBuilder.Entity<Martyr>().ToTable("Martyrs");
            modelBuilder.Entity<Prisoner>().ToTable("Prisoners");
            modelBuilder.Entity<Missing>().ToTable("Missings");
        }
    }

    
}
