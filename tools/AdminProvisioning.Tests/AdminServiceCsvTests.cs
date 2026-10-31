using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using VictimStatistics.Data;
using VictimStatistics.Models;
using VictimStatistics.Services;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class AdminServiceCsvTests
{
    [Fact]
    public void ExportToCsv_quotes_special_characters_neutralizes_formulas_and_keeps_utf8_bom()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"csv-test-{Guid.NewGuid():N}")
            .Options;

        using var context = new ApplicationDbContext(options);
        context.Victims.AddRange(
            CreateVictim("123456789", $"Name, \"quoted\"{Environment.NewLine}Second line"),
            CreateVictim("=1+1", "Equals"),
            CreateVictim("+1+1", "Plus"),
            CreateVictim("-1+1", "Minus"),
            CreateVictim("@SUM(1,1)", "At"),
            CreateVictim("987654321", "\t\uFEFF=CMD()"));
        context.SaveChanges();

        var bytes = new AdminService(context, new EphemeralDataProtectionProvider()).ExportToCsv();
        var text = Encoding.UTF8.GetString(bytes);

        Assert.True(bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()));
        Assert.Contains(
            $"\"Name, \"\"quoted\"\"{Environment.NewLine}Second line\"",
            text);
        Assert.Contains("\"'=1+1\"", text);
        Assert.Contains("\"'+1+1\"", text);
        Assert.Contains("\"'-1+1\"", text);
        Assert.Contains("\"'@SUM(1,1)\"", text);
        Assert.Contains("\"'\t\uFEFF=CMD()\"", text);
        Assert.DoesNotContain("\"\t\uFEFF=CMD()\"", text);
    }

    private static Martyr CreateVictim(string nationalId, string fullName) =>
        new()
        {
            NationalId = nationalId,
            FullName = fullName,
            BirthDate = new DateTime(1990, 1, 1),
            Gender = GenderType.Male,
            ProviderType = FinancialProviderType.Bank,
            FinancialAccountNumber = "synthetic-account",
            Address = AddressArea.CenterCity,
            MaritalStatus = SocialStatus.Single,
            PhoneNumber = "0590000000",
            MartyrdomDate = new DateTime(2020, 1, 1)
        };
}
