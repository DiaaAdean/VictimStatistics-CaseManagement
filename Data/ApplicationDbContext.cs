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
            base.OnModelCreating(modelBuilder); // ضروري لـ Identity

            // 1. استراتيجية الوراثة (Standard TPT)
            modelBuilder.Entity<Victim>().UseTptMappingStrategy();

            // 2. الحل الصحيح لتحويل كل الـ Enums لنصوص تلقائياً
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    // التحقق إذا كان نوع الحقل Enum أو Enum قابل للإلغاء (Nullable)
                    var type = property.ClrType;
                    if (type.IsEnum || (Nullable.GetUnderlyingType(type)?.IsEnum ?? false))
                    {
                        // استخدام الـ Converter بشكل صحيح
                        // الدالة الصحيحة هي HasConversion وليس SetPropertyValueConverter
                        property.SetValueConverter(
                            (Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter)
                            Activator.CreateInstance(typeof(Microsoft.EntityFrameworkCore.Storage.ValueConversion.EnumToStringConverter<>)
                            .MakeGenericType(Nullable.GetUnderlyingType(type) ?? type))
                        );
                    }
                }
            }

            // 3. تأكيد أسماء الجداول بالجمع (Standard)
            modelBuilder.Entity<Victim>().ToTable("Victims");
            modelBuilder.Entity<Martyr>().ToTable("Martyrs");
            modelBuilder.Entity<Prisoner>().ToTable("Prisoners");
            modelBuilder.Entity<Missing>().ToTable("Missings");
        }
    }

    
}
