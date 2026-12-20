using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicFlow.Server.Common.Data;
using ClinicFlow.Server.Modules.Appointments.Contracts;
using ClinicFlow.Server.Modules.Directory.Contracts;
using ClinicFlow.Server.Modules.Identity.Contracts;
using ClinicFlow.Server.Modules.MedicalRecords.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicFlow.Tests;

public sealed class ClinicFlowApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection",
            "Host=localhost;Port=5433;Database=clinicflow;Username=clinicflow;Password=clinicflow_dev_password_change_me");
        builder.UseSetting("ConnectionStrings:Redis", "localhost:6380");
        builder.UseSetting("Jwt:Issuer", "ClinicFlow");
        builder.UseSetting("Jwt:Audience", "ClinicFlow.Clients");
        builder.UseSetting("Jwt:SigningKey", "ClinicFlow_Super_Secret_Dev_Signing_Key_Min_32_Chars_2026!");
    }
}

public sealed class ClinicFlowIntegrationTests(ClinicFlowApiFactory factory) : IClassFixture<ClinicFlowApiFactory>
{
    [Fact]
    public async Task HealthEndpoint_ReturnsHealthyForPostgresAndRedis()
    {
        var client = factory.CreateClient();
        var res = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", json.GetProperty("status").GetString());
        Assert.Equal("Healthy", json.GetProperty("database").GetString());
        Assert.Equal("Healthy", json.GetProperty("redis").GetString());

        var pulseRes = await client.GetAsync("/api/directory/pulse");
        Assert.Equal(HttpStatusCode.OK, pulseRes.StatusCode);
        var pulse = await pulseRes.Content.ReadFromJsonAsync<ClinicPulseDto>();
        Assert.NotNull(pulse);
        Assert.True(pulse.ActiveDoctors >= 14);
        Assert.True(pulse.ActiveSpecialties >= 8);
        Assert.True(pulse.TotalSlots > 0);
        Assert.Equal(pulse.TotalSlots - pulse.BookedSlots, pulse.AvailableSlots);
        var expectedPct = pulse.AvailableSlots == 0
            ? 0
            : (pulse.BookedSlots == 0 ? 100 : Math.Clamp((int)Math.Round(pulse.AvailableSlots * 100.0 / pulse.TotalSlots, MidpointRounding.AwayFromZero), 1, 99));
        Assert.Equal(expectedPct, pulse.OccupancyPercent);
    }

    [Fact]
    public async Task DualAuth_WebSetsHttpOnlyCookies_AndMobileReturnsBearerAndRotatesRefresh()
    {
        var webClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var webRes = await webClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("patient@clinicflow.dev", "Patient123!"));
        Assert.Equal(HttpStatusCode.OK, webRes.StatusCode);
        Assert.Contains(webRes.Headers.GetValues("Set-Cookie"), c => c.Contains("cf_access_token") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));

        var mobileClient = factory.CreateClient();
        mobileClient.DefaultRequestHeaders.Add("X-Client-Type", "mobile");
        var mobRes = await mobileClient.PostAsJsonAsync("/api/auth/login", new LoginRequest("patient@clinicflow.dev", "Patient123!"));
        Assert.Equal(HttpStatusCode.OK, mobRes.StatusCode);

        var mobileAuth = await mobRes.Content.ReadFromJsonAsync<MobileAuthResponse>();
        Assert.NotNull(mobileAuth);
        Assert.False(string.IsNullOrWhiteSpace(mobileAuth.AccessToken));

        var refreshRes = await mobileClient.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(mobileAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);

        // Replay old refresh token should trigger reuse detection -> 401
        var replayRes = await mobileClient.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(mobileAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, replayRes.StatusCode);
    }

    [Fact]
    public async Task BookingSameSlotTwice_ReturnsConflict_AndProtectsConcurrency()
    {
        var email1 = $"testp1_{Guid.NewGuid():N}@clinicflow.dev";
        var email2 = $"testp2_{Guid.NewGuid():N}@clinicflow.dev";
        var (client1, user1Id) = await RegisterMobilePatientAsync(email1, "Test Patient 1");
        var (client2, user2Id) = await RegisterMobilePatientAsync(email2, "Test Patient 2");

        var doctors = await client1.GetFromJsonAsync<List<DoctorDto>>("/api/directory/doctors");
        Assert.NotNull(doctors);

        Guid docId = Guid.Empty;
        TimeSlotDto? availableSlot = null;
        for (var d = 0; d < doctors.Count && availableSlot is null; d++)
        {
            for (var offset = 7; offset <= 28 && availableSlot is null; offset++)
            {
                var candidateDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(offset));
                var slots = await client1.GetFromJsonAsync<List<TimeSlotDto>>($"/api/appointments/slots?doctorId={doctors[d].Id}&date={candidateDate:yyyy-MM-dd}");
                availableSlot = slots?.FirstOrDefault(s => s.IsAvailable);
                if (availableSlot is not null)
                {
                    docId = doctors[d].Id;
                }
            }
        }
        Assert.NotNull(availableSlot);
        var slotStart = availableSlot!.StartAtUtc;

        var firstBook = await client1.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(docId, slotStart, "Checkup"));
        Assert.Equal(HttpStatusCode.Created, firstBook.StatusCode);
        var createdAppt = await firstBook.Content.ReadFromJsonAsync<AppointmentDto>();

        var secondBook = await client2.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(docId, slotStart, "Double book attempt"));
        Assert.Equal(HttpStatusCode.Conflict, secondBook.StatusCode);

        await CleanupTestUsersAndAppointmentsAsync([user1Id, user2Id], createdAppt is null ? [] : [createdAppt.Id]);
    }

    [Fact]
    public async Task MedicalRecord_EnforcesIdorProtection_AndAdminAnalyticsRequiresAdmin()
    {
        var doctorClient = await CreateAuthenticatedMobileClientAsync("layla@clinicflow.dev", "Doctor123!");
        var (patientClient, patientId) = await RegisterMobilePatientAsync($"testrec_{Guid.NewGuid():N}@clinicflow.dev", "Record Test Patient");
        var adminClient = await CreateAuthenticatedMobileClientAsync("admin@clinicflow.dev", "Admin123!");

        // Patient cannot access admin analytics
        var forbiddenAdmin = await patientClient.GetAsync("/api/admin/analytics");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAdmin.StatusCode);

        var okAdmin = await adminClient.GetAsync("/api/admin/analytics");
        Assert.Equal(HttpStatusCode.OK, okAdmin.StatusCode);

        // Admin cannot access Doctor Console or Patient Booking / Vault endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/appointments/doctor-queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/directory/doctor-portal")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/records/my")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/appointments/my")).StatusCode);

        // Book a dedicated appointment for Dr. Layla so we don't mutate seeded demo appointments
        var doctors = await patientClient.GetFromJsonAsync<List<DoctorDto>>("/api/directory/doctors");
        var layla = doctors!.First(d => d.FullName.Contains("Layla", StringComparison.OrdinalIgnoreCase));
        var daysUntilMonday = ((int)DayOfWeek.Monday - (int)DateTime.UtcNow.DayOfWeek + 7) % 7;
        if (daysUntilMonday == 0) daysUntilMonday = 7;
        var slotDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysUntilMonday + 14));
        var slots = await patientClient.GetFromJsonAsync<List<TimeSlotDto>>($"/api/appointments/slots?doctorId={layla.Id}&date={slotDate:yyyy-MM-dd}");
        var slot = slots!.First(s => s.IsAvailable);

        var bookRes = await patientClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(layla.Id, slot.StartAtUtc, "Test ECG"));
        Assert.Equal(HttpStatusCode.Created, bookRes.StatusCode);
        var appt = await bookRes.Content.ReadFromJsonAsync<AppointmentDto>();

        var recordRes = await doctorClient.PostAsJsonAsync("/api/records", new UpsertMedicalRecordRequest(
            appt!.Id,
            "Mild Sinus Tachycardia",
            "Recommend hydration and follow-up ECG.",
            "120/78",
            76,
            36.7m,
            [new PrescriptionInput("Magnesium Glycinate", "400mg", "Before sleep", 30)]));
        Assert.Equal(HttpStatusCode.OK, recordRes.StatusCode);

        var createdRecord = await recordRes.Content.ReadFromJsonAsync<MedicalRecordDto>();
        Assert.NotNull(createdRecord);
        Assert.Single(createdRecord.Prescriptions);

        // Doctor can fetch record by appointment and in doctor-portal records list, then edit it completely
        var byApptRes = await doctorClient.GetAsync($"/api/records/by-appointment/{appt.Id}");
        Assert.Equal(HttpStatusCode.OK, byApptRes.StatusCode);

        var portalRecordsRes = await doctorClient.GetFromJsonAsync<List<MedicalRecordDto>>($"/api/records/doctor-portal?doctorId={layla.Id}");
        Assert.NotNull(portalRecordsRes);
        Assert.Contains(portalRecordsRes, r => r.Id == createdRecord.Id);

        var updatedRes = await doctorClient.PostAsJsonAsync("/api/records", new UpsertMedicalRecordRequest(
            appt.Id,
            "Resolved Sinus Tachycardia",
            "Follow-up normal. Reduced supplement dosage.",
            "118/76",
            70,
            36.6m,
            [
                new PrescriptionInput("Magnesium Glycinate", "200mg", "Before sleep", 14),
                new PrescriptionInput("Vitamin D3", "1000 IU", "Morning", 30)
            ]));
        Assert.Equal(HttpStatusCode.OK, updatedRes.StatusCode);
        var updatedRecord = await updatedRes.Content.ReadFromJsonAsync<MedicalRecordDto>();
        Assert.NotNull(updatedRecord);
        Assert.Equal(createdRecord.Id, updatedRecord.Id);
        Assert.Equal("Resolved Sinus Tachycardia", updatedRecord.Diagnosis);
        Assert.Equal("118/76", updatedRecord.BloodPressure);
        Assert.Equal(2, updatedRecord.Prescriptions.Count);
        Assert.NotNull(updatedRecord.UpdatedAtUtc);

        // Spoofed HTML upload disguised as image/png must be rejected by magic-byte + extension validation
        using var evilForm = new MultipartFormDataContent();
        using var evilBytes = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
        evilBytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        evilForm.Add(evilBytes, "file", "xss.html");
        var spoofedRes = await doctorClient.PostAsync($"/api/records/{createdRecord.Id}/attachments", evilForm);
        Assert.Equal(HttpStatusCode.BadRequest, spoofedRes.StatusCode);

        // Doctor can upload a real PNG, owning patient can download it, unauthenticated/intruder cannot, then doctor deletes it
        using var form = new MultipartFormDataContent();
        using var bytes = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        bytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(bytes, "file", "ecg-report.png");

        var uploadAttRes = await doctorClient.PostAsync($"/api/records/{createdRecord.Id}/attachments", form);
        Assert.Equal(HttpStatusCode.Created, uploadAttRes.StatusCode);
        var uploadedAtt = await uploadAttRes.Content.ReadFromJsonAsync<MedicalAttachmentDto>();
        Assert.NotNull(uploadedAtt);
        Assert.StartsWith($"/api/records/{createdRecord.Id}/attachments/", uploadedAtt.Url);

        var anonDownload = await factory.CreateClient().GetAsync(uploadedAtt.Url);
        Assert.Equal(HttpStatusCode.Unauthorized, anonDownload.StatusCode);

        var ownerDownload = await patientClient.GetAsync(uploadedAtt.Url);
        Assert.Equal(HttpStatusCode.OK, ownerDownload.StatusCode);

        // Another patient gets 403 Forbidden (IDOR protection) on both record and attachment download
        var (intruderClient, intruderId) = await RegisterMobilePatientAsync($"intruder_{Guid.NewGuid():N}@clinicflow.dev", "Intruder");

        var idorDownload = await intruderClient.GetAsync(uploadedAtt.Url);
        Assert.Equal(HttpStatusCode.Forbidden, idorDownload.StatusCode);

        var deleteAttRes = await doctorClient.DeleteAsync($"/api/records/{createdRecord.Id}/attachments/{uploadedAtt.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteAttRes.StatusCode);

        // Owning patient can read the updated record without deleted attachment
        var ownerRead = await patientClient.GetAsync($"/api/records/{createdRecord.Id}");
        Assert.Equal(HttpStatusCode.OK, ownerRead.StatusCode);
        var patientView = await ownerRead.Content.ReadFromJsonAsync<MedicalRecordDto>();
        Assert.NotNull(patientView);
        Assert.Equal("Resolved Sinus Tachycardia", patientView.Diagnosis);
        Assert.Empty(patientView.Attachments);

        var idorAttempt = await intruderClient.GetAsync($"/api/records/{createdRecord.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, idorAttempt.StatusCode);

        // Non-aligned booking time (10:01) and invalid SlotMinutes=0 schedule must be rejected with 400
        var misalignedBook = await patientClient.PostAsJsonAsync("/api/appointments",
            new BookAppointmentRequest(layla.Id, slot.StartAtUtc.AddMinutes(1), "Misaligned"));
        Assert.Equal(HttpStatusCode.BadRequest, misalignedBook.StatusCode);

        var invalidSchedRes = await doctorClient.PutAsJsonAsync($"/api/directory/doctors/{layla.Id}/schedule",
            new UpdateScheduleRequest([new DoctorScheduleDto(DayOfWeek.Sunday, "09:00", "17:00", 0, true)]));
        Assert.Equal(HttpStatusCode.BadRequest, invalidSchedRes.StatusCode);

        await CleanupTestUsersAndAppointmentsAsync([patientId, intruderId], [appt.Id], [createdRecord.Id]);
    }

    [Fact]
    public async Task SecurityHeaders_AndFluentValidation_AreEnforced()
    {
        var client = factory.CreateClient();
        var healthRes = await client.GetAsync("/api/health");
        Assert.Equal("nosniff", healthRes.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", healthRes.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", healthRes.Headers.GetValues("Referrer-Policy").Single());

        var invalidReg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("not-an-email", "A", "123"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidReg.StatusCode);
    }

    [Fact]
    public async Task SharedDoctorPortal_ManagesSeededDoctors_AndIsolatesCustomAddedDoctor()
    {
        var sharedDoctorClient = await CreateAuthenticatedMobileClientAsync("layla@clinicflow.dev", "Doctor123!");
        var adminClient = await CreateAuthenticatedMobileClientAsync("admin@clinicflow.dev", "Admin123!");

        var specialties = await adminClient.GetFromJsonAsync<List<SpecialtyDto>>("/api/directory/specialties");
        Assert.NotNull(specialties);
        var specId = specialties[0].Id;

        var customEmail = $"customdoc_{Guid.NewGuid():N}@clinicflow.dev";
        var createDocRes = await adminClient.PostAsJsonAsync("/api/directory/doctors", new CreateDoctorRequest(
            customEmail,
            "Dr. Custom Test",
            "د. مخصص للاختبار",
            "Doctor123!",
            specId,
            "Custom added doctor bio",
            "Room 999",
            80m,
            5));
        Assert.Equal(HttpStatusCode.Created, createDocRes.StatusCode);
        var customDoc = await createDocRes.Content.ReadFromJsonAsync<DoctorDto>();
        Assert.NotNull(customDoc);

        try
        {
            var portalDoctors = await sharedDoctorClient.GetFromJsonAsync<List<DoctorDto>>("/api/directory/doctor-portal");
            Assert.NotNull(portalDoctors);
            Assert.True(portalDoctors.Count >= 14);
            Assert.DoesNotContain(portalDoctors, d => d.Id == customDoc.Id);

            // Shared portal user can inspect another seeded doctor's queue
            var otherSeeded = portalDoctors.First(d => d.Id != portalDoctors[0].Id);
            var seededQueueRes = await sharedDoctorClient.GetAsync($"/api/appointments/doctor-queue?doctorId={otherSeeded.Id}");
            Assert.Equal(HttpStatusCode.OK, seededQueueRes.StatusCode);

            // Shared portal user cannot access custom-added doctor's queue
            var blockedCustomQueue = await sharedDoctorClient.GetAsync($"/api/appointments/doctor-queue?doctorId={customDoc.Id}");
            Assert.Equal(HttpStatusCode.Forbidden, blockedCustomQueue.StatusCode);

            // Custom-added doctor logs in with its own email and sees only its own profile
            var customClient = await CreateAuthenticatedMobileClientAsync(customEmail, "Doctor123!");
            var customPortal = await customClient.GetFromJsonAsync<List<DoctorDto>>("/api/directory/doctor-portal");
            Assert.NotNull(customPortal);
            Assert.Single(customPortal);
            Assert.Equal(customDoc.Id, customPortal[0].Id);

            var ownQueue = await customClient.GetAsync($"/api/appointments/doctor-queue?doctorId={customDoc.Id}");
            Assert.Equal(HttpStatusCode.OK, ownQueue.StatusCode);

            var forbiddenSeeded = await customClient.GetAsync($"/api/appointments/doctor-queue?doctorId={otherSeeded.Id}");
            Assert.Equal(HttpStatusCode.Forbidden, forbiddenSeeded.StatusCode);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.DoctorSchedules.Where(s => s.DoctorId == customDoc.Id).ExecuteDeleteAsync();
            await db.Doctors.Where(d => d.Id == customDoc.Id).ExecuteDeleteAsync();
            await db.RefreshTokens.Where(t => t.UserId == customDoc.UserId).ExecuteDeleteAsync();
            await db.Users.Where(u => u.Id == customDoc.UserId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task RealtimeSignalR_BroadcastsEventsWithRoleIsolation()
    {
        var (adminClient, adminToken) = await CreateAuthenticatedMobileClientWithTokenAsync("admin@clinicflow.dev", "Admin123!");
        var (patientClient, patientId, patientToken) = await RegisterMobilePatientWithTokenAsync($"rt_{Guid.NewGuid():N}@clinicflow.dev", "Realtime Patient");
        var (docClient, docToken) = await CreateAuthenticatedMobileClientWithTokenAsync("layla@clinicflow.dev", "Doctor123!");

        var specialties = await adminClient.GetFromJsonAsync<List<SpecialtyDto>>("/api/directory/specialties");
        var customEmail = $"rt_doc_{Guid.NewGuid():N}@clinicflow.dev";
        var createDocRes = await adminClient.PostAsJsonAsync("/api/directory/doctors", new CreateDoctorRequest(
            customEmail, "Dr. Realtime Isolated", "د. معزول", "Doctor123!", specialties![0].Id,
            "Isolated bio", "Room 901", 60m, 4));
        createDocRes.EnsureSuccessStatusCode();
        var customDoc = await createDocRes.Content.ReadFromJsonAsync<DoctorDto>();

        var (_, customToken) = await CreateAuthenticatedMobileClientWithTokenAsync(customEmail, "Doctor123!");

        var anonHub = BuildTestHubConnection(null);
        var patientHub = BuildTestHubConnection(patientToken);
        var laylaHub = BuildTestHubConnection(docToken);
        var adminHub = BuildTestHubConnection(adminToken);
        var customDocHub = BuildTestHubConnection(customToken);

        var anonPulseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var anonApptReceived = false;
        var patientBookedTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var laylaBookedTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var adminBookedTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var customDocApptReceived = false;
        var patientCheckedInTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var laylaCheckedInTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var patientRecordTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var adminRecordReceived = false;
        var customDocRecordReceived = false;

        anonHub.On<JsonElement>("ClinicPulseChanged", _ => anonPulseTcs.TrySetResult(true));
        anonHub.On<JsonElement>("AppointmentUpdated", _ => anonApptReceived = true);
        customDocHub.On<JsonElement>("AppointmentUpdated", _ => customDocApptReceived = true);
        customDocHub.On<JsonElement>("MedicalRecordUpdated", _ => customDocRecordReceived = true);
        adminHub.On<JsonElement>("MedicalRecordUpdated", _ => adminRecordReceived = true);

        patientHub.On<JsonElement>("AppointmentUpdated", payload =>
        {
            var status = payload.GetProperty("status").GetString() ?? "";
            if (status == "Confirmed") patientBookedTcs.TrySetResult(status);
            if (status == "CheckedIn") patientCheckedInTcs.TrySetResult(status);
        });
        laylaHub.On<JsonElement>("AppointmentUpdated", payload =>
        {
            var status = payload.GetProperty("status").GetString() ?? "";
            if (status == "Confirmed") laylaBookedTcs.TrySetResult(status);
            if (status == "CheckedIn") laylaCheckedInTcs.TrySetResult(status);
        });
        adminHub.On<JsonElement>("AppointmentUpdated", payload =>
        {
            var status = payload.GetProperty("status").GetString() ?? "";
            if (status == "Confirmed") adminBookedTcs.TrySetResult(status);
        });
        patientHub.On<JsonElement>("MedicalRecordUpdated", payload =>
        {
            var action = payload.GetProperty("action").GetString() ?? "";
            patientRecordTcs.TrySetResult(action);
        });

        Guid? createdApptId = null;
        Guid? createdRecordId = null;
        try
        {
            await Task.WhenAll(
                anonHub.StartAsync(),
                patientHub.StartAsync(),
                laylaHub.StartAsync(),
                adminHub.StartAsync(),
                customDocHub.StartAsync());

            await Task.WhenAll(
                anonHub.InvokeAsync("Ready"),
                patientHub.InvokeAsync("Ready"),
                laylaHub.InvokeAsync("Ready"),
                adminHub.InvokeAsync("Ready"),
                customDocHub.InvokeAsync("Ready"));

            var doctors = await patientClient.GetFromJsonAsync<List<DoctorDto>>("/api/directory/doctors");
            var layla = doctors!.First(d => d.FullName.Contains("Layla", StringComparison.OrdinalIgnoreCase));
            var daysUntilTuesday = ((int)DayOfWeek.Tuesday - (int)DateTime.UtcNow.DayOfWeek + 7) % 7;
            if (daysUntilTuesday == 0) daysUntilTuesday = 7;
            var slotDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysUntilTuesday + 21));
            var slots = await patientClient.GetFromJsonAsync<List<TimeSlotDto>>($"/api/appointments/slots?doctorId={layla.Id}&date={slotDate:yyyy-MM-dd}");
            var slot = slots!.First(s => s.IsAvailable);

            var bookRes = await patientClient.PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(layla.Id, slot.StartAtUtc, "SignalR Test"));
            Assert.Equal(HttpStatusCode.Created, bookRes.StatusCode);
            var appt = await bookRes.Content.ReadFromJsonAsync<AppointmentDto>();
            Assert.NotNull(appt);
            createdApptId = appt.Id;

            Assert.True(await anonPulseTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("Confirmed", await patientBookedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("Confirmed", await laylaBookedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("Confirmed", await adminBookedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));

            var checkInRes = await adminClient.PostAsync($"/api/appointments/check-in/{Uri.EscapeDataString(appt.CheckInToken)}", null);
            Assert.Equal(HttpStatusCode.OK, checkInRes.StatusCode);
            Assert.Equal("CheckedIn", await patientCheckedInTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal("CheckedIn", await laylaCheckedInTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));

            var recRes = await docClient.PostAsJsonAsync("/api/records", new UpsertMedicalRecordRequest(
                appt.Id, "Normal Sinus Rhythm", "Realtime check OK.", "120/80", 72, 36.6m, []));
            Assert.Equal(HttpStatusCode.OK, recRes.StatusCode);
            var rec = await recRes.Content.ReadFromJsonAsync<MedicalRecordDto>();
            createdRecordId = rec?.Id;

            Assert.Equal("created", await patientRecordTcs.Task.WaitAsync(TimeSpan.FromSeconds(5)));

            await Task.Delay(150);
            Assert.False(anonApptReceived);
            Assert.False(customDocApptReceived);
            Assert.False(customDocRecordReceived);
            Assert.False(adminRecordReceived);
        }
        finally
        {
            await Task.WhenAll(
                anonHub.DisposeAsync().AsTask(),
                patientHub.DisposeAsync().AsTask(),
                laylaHub.DisposeAsync().AsTask(),
                adminHub.DisposeAsync().AsTask(),
                customDocHub.DisposeAsync().AsTask());

            await CleanupTestUsersAndAppointmentsAsync(
                [patientId],
                createdApptId.HasValue ? [createdApptId.Value] : [],
                createdRecordId.HasValue ? [createdRecordId.Value] : []);

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (customDoc is not null)
            {
                await db.DoctorSchedules.Where(s => s.DoctorId == customDoc.Id).ExecuteDeleteAsync();
                await db.Doctors.Where(d => d.Id == customDoc.Id).ExecuteDeleteAsync();
                await db.RefreshTokens.Where(t => t.UserId == customDoc.UserId).ExecuteDeleteAsync();
                await db.Users.Where(u => u.Id == customDoc.UserId).ExecuteDeleteAsync();
            }
        }
    }

    private HubConnection BuildTestHubConnection(string? accessToken)
    {
        return new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/clinic"), opts =>
            {
                opts.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                opts.WebSocketFactory = async (context, ct) =>
                {
                    var wsClient = factory.Server.CreateWebSocketClient();
                    return await wsClient.ConnectAsync(context.Uri, ct);
                };
                if (!string.IsNullOrEmpty(accessToken))
                {
                    opts.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
                }
            })
            .Build();
    }

    private async Task<(HttpClient Client, string AccessToken)> CreateAuthenticatedMobileClientWithTokenAsync(string email, string password)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Type", "mobile");
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<MobileAuthResponse>();
        Assert.False(string.IsNullOrEmpty(auth?.AccessToken));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.AccessToken);
    }

    private async Task<(HttpClient Client, Guid UserId, string AccessToken)> RegisterMobilePatientWithTokenAsync(string email, string fullName)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Type", "mobile");
        var res = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, fullName, "Pass123!"));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<MobileAuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.Id, auth.AccessToken);
    }

    private async Task<(HttpClient Client, Guid UserId)> RegisterMobilePatientAsync(string email, string fullName)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Type", "mobile");
        var res = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, fullName, "Pass123!"));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<MobileAuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.Id);
    }

    private async Task CleanupTestUsersAndAppointmentsAsync(Guid[] userIds, Guid[] appointmentIds, Guid[]? recordIds = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (recordIds is { Length: > 0 })
        {
            await db.Prescriptions.Where(p => recordIds.Contains(p.MedicalRecordId)).ExecuteDeleteAsync();
            await db.MedicalAttachments.Where(a => recordIds.Contains(a.MedicalRecordId)).ExecuteDeleteAsync();
            await db.MedicalRecords.Where(r => recordIds.Contains(r.Id)).ExecuteDeleteAsync();
        }
        if (appointmentIds.Length > 0)
        {
            await db.Appointments.Where(a => appointmentIds.Contains(a.Id)).ExecuteDeleteAsync();
        }
        if (userIds.Length > 0)
        {
            foreach (var uid in userIds)
            {
                var idText = uid.ToString();
                await db.OutboxMessages.Where(m => m.PayloadJson.Contains(idText)).ExecuteDeleteAsync();
            }
            await db.RefreshTokens.Where(t => userIds.Contains(t.UserId)).ExecuteDeleteAsync();
            await db.Notifications.Where(n => userIds.Contains(n.UserId)).ExecuteDeleteAsync();
            await db.Users.Where(u => userIds.Contains(u.Id)).ExecuteDeleteAsync();
        }
    }

    private async Task<HttpClient> CreateAuthenticatedMobileClientAsync(string email, string password)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Client-Type", "mobile");
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<MobileAuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
