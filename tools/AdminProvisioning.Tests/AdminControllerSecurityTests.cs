using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using VictimStatistics;
using VictimStatistics.Services;
using VictimStatistics.Models;
using VictimStatistics.Controllers;
using VictimStatistics.ViewModels;
using Xunit;

namespace AdminProvisioning.Tests;

public sealed class AdminControllerSecurityTests
{
    [Fact]
    public async Task Case_update_does_not_report_success_when_details_cannot_be_reloaded()
    {
        var adminService = new FakeAdminService { CaseDetailsResult = null };
        var controller = new CasesController(adminService, NullLogger<CasesController>.Instance);
        var model = new PersonDetailsViewModel
        {
            VictimId = 41,
            FullName = "Synthetic prisoner",
            NationalId = "123456789",
            BirthDate = new DateTime(1990, 1, 1),
            Gender = GenderType.Male,
            Status = VictimStatus.Prisoner,
            ProviderType = FinancialProviderType.Bank,
            SelectedBank = BankName.BankOfPalestine,
            FinancialAccountNumber = "synthetic-account",
            Address = AddressArea.CenterCity,
            MaritalStatus = SocialStatus.Single,
            PhoneNumber = "0590000000",
            ArrestDate = new DateTime(2020, 1, 1),
            CurrentPrisonName = "Synthetic prison",
            HealthStatusAfterArrest = "Synthetic health",
            Spouses = []
        };

        var result = await controller.UpdateCase(41, model);

        var response = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, response.StatusCode);
        Assert.Equal(1, adminService.UpdatePersonCalls);
    }

    [Fact]
    public async Task Case_update_rejects_polygamous_marital_status_for_female()
    {
        var adminService = new FakeAdminService();
        var controller = new CasesController(adminService, NullLogger<CasesController>.Instance);
        var model = new PersonDetailsViewModel
        {
            VictimId = 41,
            FullName = "Synthetic prisoner",
            NationalId = "123456789",
            BirthDate = new DateTime(1990, 1, 1),
            Gender = GenderType.Female,
            Status = VictimStatus.Prisoner,
            ProviderType = FinancialProviderType.Bank,
            SelectedBank = BankName.BankOfPalestine,
            FinancialAccountNumber = "synthetic-account",
            Address = AddressArea.CenterCity,
            MaritalStatus = SocialStatus.Polygamous,
            PhoneNumber = "0590000000",
            ArrestDate = new DateTime(2020, 1, 1),
            CurrentPrisonName = "Synthetic prison",
            HealthStatusAfterArrest = "Synthetic health",
            Spouses =
            [
                new FamilySpouse
                {
                    SpouseName = "Synthetic spouse",
                    SpouseNationalId = "987654321",
                    MarriageContractDate = new DateTime(2015, 1, 1)
                }
            ]
        };

        var result = await controller.UpdateCase(41, model);

        var response = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Contains(
            "حالة متعدد متاحة للذكور فقط.",
            Assert.IsAssignableFrom<IEnumerable<string>>(
                response.Value!.GetType().GetProperty("errors")!.GetValue(response.Value)));
        Assert.Equal(0, adminService.UpdatePersonCalls);
    }

    [Fact]
    public async Task Case_update_rejects_missing_transition_without_required_subtype_data()
    {
        var adminService = new FakeAdminService();
        var controller = new CasesController(adminService, NullLogger<CasesController>.Instance);
        var model = new PersonDetailsViewModel
        {
            VictimId = 41,
            FullName = "Synthetic missing person",
            NationalId = "123456789",
            BirthDate = new DateTime(1990, 1, 1),
            Gender = GenderType.Male,
            Status = VictimStatus.Missing,
            ProviderType = FinancialProviderType.Bank,
            SelectedBank = BankName.BankOfPalestine,
            FinancialAccountNumber = "synthetic-account",
            Address = AddressArea.CenterCity,
            MaritalStatus = SocialStatus.Single,
            PhoneNumber = "0590000000",
            Spouses = []
        };

        var result = await controller.UpdateCase(41, model);

        var response = Assert.IsType<BadRequestObjectResult>(result);
        var errors = Assert.IsAssignableFrom<IEnumerable<string>>(
            response.Value!.GetType().GetProperty("errors")!.GetValue(response.Value));
        Assert.Contains("تاريخ الاختفاء مطلوب", errors);
        Assert.Contains("آخر مكان معروف مطلوب", errors);
        Assert.Equal(0, adminService.UpdatePersonCalls);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Case_update_accepts_consistent_children_flags(
        bool hasLivingChildren,
        bool hasChildrenUnder15)
    {
        var adminService = new FakeAdminService();
        var controller = new CasesController(adminService, NullLogger<CasesController>.Instance);
        var model = ValidPrisonerUpdateModel();
        model.HasLivingChildren = hasLivingChildren;
        model.LivingChildrenCount = hasLivingChildren ? 2 : null;
        model.HasChildrenUnder15 = hasChildrenUnder15;
        model.ChildrenUnder15Count = hasChildrenUnder15 ? 1 : null;

        var result = await controller.UpdateCase(41, model);

        if (result is BadRequestObjectResult badRequest)
        {
            var errors = Assert.IsAssignableFrom<IEnumerable<string>>(
                badRequest.Value!.GetType().GetProperty("errors")!.GetValue(badRequest.Value));
            Assert.Fail(string.Join(" | ", errors));
        }

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(1, adminService.UpdatePersonCalls);
    }

    [Fact]
    public async Task Case_update_rejects_under_fifteen_children_without_living_children_before_service_call()
    {
        var adminService = new FakeAdminService();
        var controller = new CasesController(adminService, NullLogger<CasesController>.Instance);
        var model = ValidPrisonerUpdateModel();
        model.HasLivingChildren = false;
        model.LivingChildrenCount = null;
        model.HasChildrenUnder15 = true;
        model.ChildrenUnder15Count = 1;

        var result = await controller.UpdateCase(41, model);

        var response = Assert.IsType<BadRequestObjectResult>(result);
        var errors = Assert.IsAssignableFrom<IEnumerable<string>>(
            response.Value!.GetType().GetProperty("errors")!.GetValue(response.Value));
        Assert.Contains(
            "لا يمكن تحديد أبناء دون 15 سنة دون وجود أبناء أحياء.",
            errors);
        Assert.Equal(0, adminService.UpdatePersonCalls);
    }

    [Fact]
    public void Case_page_clears_child_options_and_counts_when_living_children_are_unchecked()
    {
        var repoRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (repoRoot is not null
            && !File.Exists(Path.Combine(repoRoot.FullName, "VictimStatistics.csproj")))
        {
            repoRoot = repoRoot.Parent;
        }

        Assert.NotNull(repoRoot);
        var source = File.ReadAllText(Path.Combine(repoRoot!.FullName, "Views", "Admin", "Case.cshtml"));

        Assert.Contains("if (!hasLivingChildrenForRules)", source);
        Assert.Contains("setField('hasChildrenUnder15', false);", source);
        Assert.Contains("setField('livingChildrenCount', null);", source);
        Assert.Contains("setField('childrenUnder15Count', null);", source);
        Assert.Contains("else if (!hasChildrenUnder15ForRules)", source);
    }

    private static PersonDetailsViewModel ValidPrisonerUpdateModel() => new()
    {
        VictimId = 41,
        FullName = "Synthetic prisoner",
        NationalId = "123456789",
        BirthDate = new DateTime(1990, 1, 1),
        Gender = GenderType.Male,
        Status = VictimStatus.Prisoner,
        ProviderType = FinancialProviderType.Bank,
        SelectedBank = BankName.BankOfPalestine,
        FinancialAccountNumber = "synthetic-account",
        Address = AddressArea.CenterCity,
        MaritalStatus = SocialStatus.Married,
        PhoneNumber = "0590000000",
        ArrestDate = new DateTime(2020, 1, 1),
        CurrentPrisonName = "Synthetic prison",
        HealthStatusAfterArrest = "Synthetic health",
        Spouses =
        [
            new FamilySpouse
            {
                SpouseName = "Synthetic spouse",
                SpouseNationalId = "987654321",
                MarriageContractDate = new DateTime(2015, 1, 1)
            }
        ]
    };

    [Fact]
    public async Task Anonymous_user_is_rejected_from_admin_dashboard()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/Admin/Index");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.AdminService.DashboardCalls);
    }

    [Fact]
    public async Task Authenticated_user_without_admin_role_is_forbidden()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-user");

        var response = await client.GetAsync("/Admin/Index");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.AdminService.DashboardCalls);
    }

    [Fact]
    public async Task Admin_user_can_access_dashboard()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");

        var response = await client.GetAsync("/Admin/Index");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.AdminService.DashboardCalls);
    }

    [Theory]
    [InlineData("/Admin/Edit/Martyr/41")]
    [InlineData("/Admin/Edit/Missing/42")]
    [InlineData("/Admin/Edit/Prisoner/43")]
    public async Task Admin_user_can_open_record_edit_page(string path)
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("ConcurrencyToken", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Anonymous_user_cannot_open_record_edit_page()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/Admin/Edit/Martyr/41");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.AdminService.EditLookupCalls);
    }

    [Fact]
    public async Task Non_admin_cannot_open_record_edit_page()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-user");

        var response = await client.GetAsync("/Admin/Edit/Martyr/41");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.AdminService.EditLookupCalls);
    }

    [Fact]
    public async Task Anonymous_user_cannot_post_record_edit()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.PostAsync(
            "/Admin/Edit/Martyr/41",
            new FormUrlEncodedContent(ValidEditForm()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.AdminService.EditUpdateCalls);
    }

    [Fact]
    public async Task Non_admin_cannot_post_record_edit()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-user");

        var response = await client.PostAsync(
            "/Admin/Edit/Martyr/41",
            new FormUrlEncodedContent(ValidEditForm()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.AdminService.EditUpdateCalls);
    }

    [Fact]
    public async Task Record_edit_post_without_antiforgery_token_is_rejected()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");

        var response = await client.PostAsync(
            "/Admin/Edit/Martyr/41",
            new FormUrlEncodedContent(ValidEditForm()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, factory.AdminService.EditUpdateCalls);
    }

    [Fact]
    public async Task Invalid_record_edit_model_does_not_reach_update_service()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");
        using var page = await client.GetAsync("/Admin/Edit/Martyr/41");
        var token = GetAntiforgeryToken(await page.Content.ReadAsStringAsync());
        var form = ValidEditForm();
        form["NationalId"] = "invalid";
        form["__RequestVerificationToken"] = token;

        using var response = await client.PostAsync(
            "/Admin/Edit/Martyr/41",
            new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, factory.AdminService.EditUpdateCalls);
    }

    [Fact]
    public async Task Record_edit_post_does_not_bind_protected_fields_from_the_request()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");
        using var page = await client.GetAsync("/Admin/Edit/Martyr/41");
        var token = GetAntiforgeryToken(await page.Content.ReadAsStringAsync());
        var form = ValidEditForm();
        form["__RequestVerificationToken"] = token;
        form["Gender"] = ((int)GenderType.Female).ToString();
        form["MaritalStatus"] = ((int)SocialStatus.Married).ToString();
        form["Status"] = ((int)VictimStatus.Prisoner).ToString();
        form["RecordedAt"] = "2099-01-01";
        form["VictimId"] = "9999";

        using var response = await client.PostAsync(
            "/Admin/Edit/Martyr/41",
            new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(1, factory.AdminService.EditUpdateCalls);
        Assert.NotNull(factory.AdminService.LastEditModel);
        Assert.Equal(GenderType.None, factory.AdminService.LastEditModel!.Gender);
        Assert.Equal(SocialStatus.None, factory.AdminService.LastEditModel.MaritalStatus);
        Assert.Equal(VictimStatus.None, factory.AdminService.LastEditModel.Status);
    }

    [Fact]
    public async Task Admin_case_search_uses_post_body_and_reaches_the_service()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");
        using var page = await client.GetAsync("/Admin/Index");
        var token = GetAntiforgeryToken(await page.Content.ReadAsStringAsync());

        using var request = new HttpRequestMessage(HttpMethod.Post, "/Admin/GetCases")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["page"] = "1",
                ["name"] = "",
                ["id"] = "١٢٣٤٥٦٧٨٩",
                ["type"] = ""
            })
        };
        request.Headers.Add("RequestVerificationToken", token);
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        request.Headers.Add("Accept", "application/json");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("?", request.RequestUri!.OriginalString);
        Assert.Equal(1, factory.AdminService.GetCasesCalls);
        Assert.Equal("123456789", factory.AdminService.LastIdFilter);
    }

    [Fact]
    public async Task Anonymous_case_search_is_rejected_before_service_call()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.PostAsync(
            "/Admin/GetCases",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["page"] = "1" }));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, factory.AdminService.GetCasesCalls);
    }

    [Fact]
    public async Task Authenticated_non_admin_case_search_is_forbidden()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-user");

        var response = await client.PostAsync(
            "/Admin/GetCases",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["page"] = "1" }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, factory.AdminService.GetCasesCalls);
    }

    [Theory]
    [InlineData("Martyr", "/Martyr/CreateMartyr")]
    [InlineData("Prisoner", "/Prisoner/CreatePrisoner")]
    [InlineData("Missing", "/Missing/CreateMissing")]
    public async Task Identity_check_redirect_does_not_put_identity_in_url(
        string status,
        string expectedPath)
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        using var response = await client.PostAsync(
            "/Register/ValidateIdentity",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["nationalId"] = "١٢٣٤٥٦٧٨٩",
                ["status"] = status
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain("?", response.Headers.Location!.OriginalString);
        Assert.Equal("123456789", factory.RegistrationService.LastCheckedNationalId);
        Assert.Contains(expectedPath, response.Headers.Location.OriginalString);

        using var formPage = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, formPage.StatusCode);
        Assert.Contains("value=\"123456789\"", await formPage.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Legacy_identity_query_link_redirects_to_clean_form_url()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        using var legacyResponse = await client.GetAsync("/Martyr/CreateMartyr?id=123456789");
        Assert.Equal(HttpStatusCode.Redirect, legacyResponse.StatusCode);
        Assert.DoesNotContain("?", legacyResponse.Headers.Location!.OriginalString);
        Assert.Contains("/Martyr/CreateMartyr", legacyResponse.Headers.Location.OriginalString);

        using var formPage = await client.GetAsync(legacyResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, formPage.StatusCode);
        Assert.Contains("value=\"123456789\"", await formPage.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Delete_without_antiforgery_token_is_rejected_before_service_call()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");
        using var content = JsonContentForDelete("synthetic-national-id");

        var response = await client.PostAsync("/Admin/DeleteCase", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, factory.AdminService.DeleteCalls);
    }

    [Fact]
    public async Task Delete_with_invalid_antiforgery_token_is_rejected_before_service_call()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");
        using var page = await client.GetAsync("/Admin/Index");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/Admin/DeleteCase")
        {
            Content = JsonContentForDelete("synthetic-national-id")
        };
        request.Headers.Add("RequestVerificationToken", "invalid-token");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, factory.AdminService.DeleteCalls);
    }

    [Fact]
    public async Task Delete_with_token_and_cookie_from_admin_page_reaches_fake_service()
    {
        using var factory = new AdminWebApplicationFactory();
        using var client = CreateAuthenticatedClient(factory, "test-admin", "Admin");
        using var page = await client.GetAsync("/Admin/Index");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var token = GetAntiforgeryToken(await page.Content.ReadAsStringAsync());

        using var request = new HttpRequestMessage(HttpMethod.Post, "/Admin/DeleteCase")
        {
            Content = JsonContentForDelete("synthetic-national-id")
        };
        request.Headers.Add("RequestVerificationToken", token);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.AdminService.DeleteCalls);
        Assert.Equal("synthetic-national-id", factory.AdminService.LastDeletedNationalId);
    }

    private static HttpClient CreateAuthenticatedClient(
        AdminWebApplicationFactory factory,
        string userName,
        string? role = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        client.DefaultRequestHeaders.Add("X-Test-User", userName);
        if (role is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
        }

        return client;
    }

    private static StringContent JsonContentForDelete(string nationalId) =>
        new($"{{\"nationalId\":\"{nationalId}\"}}", Encoding.UTF8, "application/json");

    private static string GetAntiforgeryToken(string html)
    {
        var tokenMatch = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);
        Assert.True(tokenMatch.Success, "The dashboard did not render an antiforgery request token.");
        return tokenMatch.Groups[1].Value;
    }

    private static Dictionary<string, string> ValidEditForm() => new()
    {
        ["NationalId"] = "123456789",
        ["FullName"] = "اختبار آلي",
        ["BirthDate"] = "1990-01-01",
        ["ProviderType"] = "1",
        ["SelectedBank"] = "1",
        ["FinancialAccountNumber"] = "synthetic-account",
        ["Address"] = "1",
        ["IsDisplaced"] = "false",
        ["HasLivingChildren"] = "false",
        ["HasChildrenUnder15"] = "false",
        ["PhoneNumber"] = "0590000000",
        ["ConcurrencyToken"] = "test-token"
    };

    private sealed class AdminWebApplicationFactory : WebApplicationFactory<Program>
    {
        public FakeAdminService AdminService { get; } = new();
        public FakeRegistrationService RegistrationService { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=unused;Database=integration-test-only;Trusted_Connection=True"
                });
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAdminService>();
                services.AddSingleton<IAdminService>(AdminService);
                services.RemoveAll<IVictimService>();
                services.AddSingleton<IVictimService>(RegistrationService);
                services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = TestAuthenticationHandler.TestSchemeName;
                        options.DefaultChallengeScheme = TestAuthenticationHandler.TestSchemeName;
                        options.DefaultForbidScheme = TestAuthenticationHandler.TestSchemeName;
                        options.DefaultScheme = TestAuthenticationHandler.TestSchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                        TestAuthenticationHandler.TestSchemeName,
                        _ => { });
            });
        }
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string TestSchemeName = "IntegrationTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var userName)
                || string.IsNullOrWhiteSpace(userName))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userName.ToString()),
                new(ClaimTypes.Name, userName.ToString())
            };
            if (Request.Headers.TryGetValue("X-Test-Role", out var role)
                && !string.IsNullOrWhiteSpace(role))
            {
                claims.Add(new Claim(ClaimTypes.Role, role.ToString()));
            }

            var identity = new ClaimsIdentity(claims, TestSchemeName);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(principal, TestSchemeName)));
        }
    }

    private sealed class FakeAdminService : IAdminService
    {
        private int dashboardCalls;
        private int deleteCalls;
        private int getCasesCalls;
        private int editLookupCalls;
        private int editUpdateCalls;
        private int updatePersonCalls;

        public int DashboardCalls => Volatile.Read(ref dashboardCalls);
        public int DeleteCalls => Volatile.Read(ref deleteCalls);
        public int GetCasesCalls => Volatile.Read(ref getCasesCalls);
        public int EditLookupCalls => Volatile.Read(ref editLookupCalls);
        public int EditUpdateCalls => Volatile.Read(ref editUpdateCalls);
        public int UpdatePersonCalls => Volatile.Read(ref updatePersonCalls);
        public PersonDetailsViewModel? CaseDetailsResult { get; set; } = new();
        public string? LastIdFilter { get; private set; }
        public string? LastDeletedNationalId { get; private set; }
        public AdminEditVictimViewModel? LastEditModel { get; private set; }

        public AdminDashboardViewModel GetDashboardStats()
        {
            Interlocked.Increment(ref dashboardCalls);
            return new AdminDashboardViewModel();
        }

        public (List<CaseRowViewModel> Cases, int TotalCount) GetCasesPage(
            int page,
            int pageSize,
            string? nameFilter,
            string? idFilter,
            string? typeFilter)
        {
            LastIdFilter = idFilter;
            Interlocked.Increment(ref getCasesCalls);
            return ([], 0);
        }

        public bool DeleteCase(string nationalId)
        {
            LastDeletedNationalId = nationalId;
            Interlocked.Increment(ref deleteCalls);
            return true;
        }

        public bool DeleteCaseByVictimId(int victimId)
        {
            Interlocked.Increment(ref deleteCalls);
            return true;
        }

        public Task<PersonDetailsViewModel?> GetCaseDetailsAsync(int id) =>
            Task.FromResult(CaseDetailsResult);

        public Task<bool> UpdatePersonAsync(PersonDetailsViewModel model)
        {
            Interlocked.Increment(ref updatePersonCalls);
            return Task.FromResult(true);
        }

        public AdminEditLookupResult GetVictimForEdit(int victimId, VictimStatus expectedStatus)
        {
            Interlocked.Increment(ref editLookupCalls);
            return new AdminEditLookupResult(AdminEditOutcome.Success, new AdminEditVictimViewModel
            {
                NationalId = "123456789",
                FullName = "اختبار آلي",
                BirthDate = new DateTime(1990, 1, 1),
                ProviderType = FinancialProviderType.Bank,
                SelectedBank = BankName.BankOfPalestine,
                FinancialAccountNumber = "synthetic-account",
                Address = AddressArea.CenterCity,
                PhoneNumber = "0590000000",
                Gender = GenderType.Male,
                MaritalStatus = SocialStatus.Single,
                Status = expectedStatus,
                MartyrdomDate = expectedStatus == VictimStatus.Martyr ? new DateTime(2020, 1, 1) : null,
                DisappearanceDate = expectedStatus == VictimStatus.Missing ? new DateTime(2020, 1, 1) : null,
                LastKnownLocation = expectedStatus == VictimStatus.Missing ? "synthetic location" : null,
                ArrestDate = expectedStatus == VictimStatus.Prisoner ? new DateTime(2020, 1, 1) : null,
                HealthStatusAfterArrest = expectedStatus == VictimStatus.Prisoner ? "synthetic status" : null,
                ConcurrencyToken = "test-token"
            });
        }

        public AdminEditUpdateResult UpdateVictim(
            int victimId,
            VictimStatus expectedStatus,
            AdminEditVictimViewModel model)
        {
            Interlocked.Increment(ref editUpdateCalls);
            LastEditModel = model;
            return new AdminEditUpdateResult(AdminEditOutcome.Success);
        }

        public byte[] ExportToCsv(string? typeFilter = null) => [];
    }

    private sealed class FakeRegistrationService : IVictimService
    {
        public string? LastCheckedNationalId { get; private set; }

        public bool CheckIdentityInCivilRegistry(string nationalId)
        {
            LastCheckedNationalId = nationalId;
            return true;
        }

        public bool IsAlreadyRegistered(string nationalId) => false;

        public bool SaveMartyrData(MartyrViewModel model) => true;
    }
}
