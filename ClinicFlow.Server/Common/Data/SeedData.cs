using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Directory.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Common.Data;

public static class SeedData
{
    public const string SharedPortalDoctorEmail = "layla@clinicflow.dev";

    public static readonly HashSet<string> SharedPortalDoctorEmails = new(StringComparer.OrdinalIgnoreCase)
    {
        "layla@clinicflow.dev",
        "hassan.cardio@clinicflow.dev",
        "nadia@clinicflow.dev",
        "faisal.neuro@clinicflow.dev",
        "kareem@clinicflow.dev",
        "reem.derm@clinicflow.dev",
        "salma@clinicflow.dev",
        "ziad.peds@clinicflow.dev",
        "rami.ortho@clinicflow.dev",
        "khaled.ortho@clinicflow.dev",
        "mona.eye@clinicflow.dev",
        "adel.ent@clinicflow.dev",
        "hana.internal@clinicflow.dev",
        "walid.internal@clinicflow.dev"
    };

    public static async Task EnsureSeededAsync(AppDbContext db, IPasswordHasher<User> hasher)
    {
        // 1. Ensure Core Users (Admin + Distinct Demo Patients)
        var existingEmails = (await db.Users.Select(u => u.Email).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!existingEmails.Contains("admin@clinicflow.dev"))
        {
            db.Users.Add(CreateUser(hasher, "admin@clinicflow.dev", "Clinic Director", ClinicRoles.Admin, "Admin123!"));
        }

        var patientSeeds = new[]
        {
            ("patient@clinicflow.dev", "Omar Khaled"),
            ("sara.patient@clinicflow.dev", "Sara Al-Mutairi"),
            ("youssef.patient@clinicflow.dev", "Youssef Mansour"),
            ("mariam.patient@clinicflow.dev", "Mariam Adel"),
            ("tariq.patient@clinicflow.dev", "Tariq Al-Zahrani")
        };

        var demoPatients = new List<User>();
        foreach (var (email, name) in patientSeeds)
        {
            if (!existingEmails.Contains(email))
            {
                var p = CreateUser(hasher, email, name, ClinicRoles.Patient, "Patient123!");
                db.Users.Add(p);
                demoPatients.Add(p);
            }
        }

        // 2. Ensure 8 Specialties
        var specialtyConfigs = new[]
        {
            ("Cardiology", "أمراض القلب", "cardiology"),
            ("Neurology", "المخ والأعصاب", "neurology"),
            ("Dermatology", "الجلدية", "dermatology"),
            ("Pediatrics", "طب الأطفال", "pediatrics"),
            ("Orthopedics", "جراحة العظام", "orthopedics"),
            ("Ophthalmology", "طب العيون", "ophthalmology"),
            ("ENT", "الأنف والأذن والحنجرة", "ent"),
            ("Internal Medicine", "الطب الباطني", "internal-medicine")
        };

        var existingSpecialties = await db.Specialties.ToDictionaryAsync(s => s.Slug, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, nameAr, slug) in specialtyConfigs)
        {
            if (!existingSpecialties.ContainsKey(slug))
            {
                var sp = Specialty.Create(name, nameAr, slug);
                db.Specialties.Add(sp);
                existingSpecialties[slug] = sp;
            }
        }

        // 3. Ensure 14 Doctors + Weekly Schedules
        var docConfigs = new[]
        {
            ("layla@clinicflow.dev", "Dr. Layla Mansour", "د. ليلى منصور", "cardiology",
                "Senior Interventional Cardiologist specializing in preventive heart care and ECG diagnostics.",
                "استشارية أمراض القلب والقسطرة التداخلية، متخصصة في الوقاية القلبية وتشخيص تخطيط القلب.",
                "Room 204", 45m, 12, 4.9, 142),
            ("hassan.cardio@clinicflow.dev", "Dr. Hassan Al-Qahtani", "د. حسن القحطاني", "cardiology",
                "Echocardiography & arrhythmia specialist managing hypertension and heart failure care.",
                "استشاري تخطيط صدى القلب واضطرابات النبض، متخصص في متابعة ضغط الدم وكفاءة القلب.",
                "Room 206", 50m, 14, 4.9, 118),
            ("nadia@clinicflow.dev", "Dr. Nadia Al-Harbi", "د. نادية الحربي", "neurology",
                "Consultant Neurologist focused on migraine therapy, sleep disorders, and neuroimaging.",
                "استشارية طب المخ والأعصاب، متخصصة في علاج الصداع النصفي واضطرابات النوم والأشعة العصبية.",
                "Room 308", 60m, 15, 5.0, 210),
            ("faisal.neuro@clinicflow.dev", "Dr. Faisal Al-Otaibi", "د. فيصل العتيبي", "neurology",
                "Neuro-rehabilitation and peripheral nerve specialist with clinical EMG expertise.",
                "أخصائي تأهيل الأعصاب والأعصاب الطرفية مع خبرة متقدمة في تخطيط العضلات والأعصاب.",
                "Room 310", 55m, 11, 4.8, 94),
            ("kareem@clinicflow.dev", "Dr. Kareem Tarek", "د. كريم طارق", "dermatology",
                "Board-certified Dermatologist treating clinical skin conditions and allergies.",
                "أخصائي الأمراض الجلدية، متخصص في علاج الحالات الجلدية السريرية والحساسية.",
                "Room 112", 35m, 9, 4.8, 98),
            ("reem.derm@clinicflow.dev", "Dr. Reem Al-Dosari", "د. ريم الدوسري", "dermatology",
                "Clinical & laser dermatologist caring for eczema, acne therapy, and skin screenings.",
                "استشارية الجلدية والليزر، متخصصة في علاج الأكزيما وحب الشباب وفحوصات البشرة.",
                "Room 114", 42m, 10, 4.9, 136),
            ("salma@clinicflow.dev", "Dr. Salma Ahmed", "د. سلمى أحمد", "pediatrics",
                "Dedicated Pediatrician covering infant wellness, immunizations, and respiratory care.",
                "أخصائية طب الأطفال، متخصصة في رعاية الرضع والتطعيمات وأمراض الجهاز التنفسي.",
                "Room 105", 40m, 11, 4.9, 164),
            ("ziad.peds@clinicflow.dev", "Dr. Ziad Mahmoud", "د. زياد محمود", "pediatrics",
                "Pediatric growth, nutrition, and childhood allergy consultant for ages 0–16.",
                "استشاري نمو وتغذية الأطفال وحساسية الصدر والغذاء من الولادة حتى سن 16 عاماً.",
                "Room 107", 38m, 8, 4.8, 87),
            ("rami.ortho@clinicflow.dev", "Dr. Rami Al-Sayed", "د. رامي السيد", "orthopedics",
                "Sports injury and joint preservation orthopedic surgeon with arthroscopy focus.",
                "استشاري جراحة العظام وإصابات الملاعب والمفاصل، متخصص في المناظير وإعادة التأهيل.",
                "Room 402", 65m, 16, 4.9, 175),
            ("khaled.ortho@clinicflow.dev", "Dr. Khaled Nabil", "د. خالد نبيل", "orthopedics",
                "Spine care and fracture management specialist offering conservative and surgical plans.",
                "أخصائي العمود الفقري وإصابات الكسور، يضع خططاً علاجية وتأهيلية دقيقة لآلام الظهر.",
                "Room 404", 55m, 12, 4.7, 79),
            ("mona.eye@clinicflow.dev", "Dr. Mona Al-Ghamdi", "د. منى الغامدي", "ophthalmology",
                "Retina & cornea consultant performing comprehensive vision diagnostics and OCT scans.",
                "استشارية طب وجراحة العيون والشبكية، متخصصة في فحص قاع العين وتصوير القرنية المقطعي.",
                "Room 218", 48m, 13, 4.9, 151),
            ("adel.ent@clinicflow.dev", "Dr. Adel Al-Sharif", "د. عادل الشريف", "ent",
                "ENT specialist treating sinusitis, vertigo, hearing assessment, and pediatric tonsils.",
                "أخصائي الأنف والأذن والحنجرة، يعالج التهابات الجيوب الأنفية والدوار وتقييم السمع.",
                "Room 214", 40m, 10, 4.8, 112),
            ("hana.internal@clinicflow.dev", "Dr. Hana Al-Mansoor", "د. هناء المنصور", "internal-medicine",
                "Internal medicine consultant managing diabetes, thyroid disorders, and preventive labs.",
                "استشارية الطب الباطني، متخصصة في متابعة السكري واضطرابات الغدة الدرقية والفحص الشامل.",
                "Room 301", 45m, 14, 4.9, 189),
            ("walid.internal@clinicflow.dev", "Dr. Walid Farouk", "د. وليد فاروق", "internal-medicine",
                "Gastroenterology & metabolic health internist focusing on chronic digestive care.",
                "أخصائي الباطنية والجهاز الهضمي، يركز على صحة الأيض وعلاج مشكلات الهضم المزمنة.",
                "Room 303", 44m, 9, 4.8, 91)
        };

        var addedDoctors = new List<Doctor>();
        foreach (var (email, name, nameAr, specSlug, bio, bioAr, room, fee, exp, rating, reviews) in docConfigs)
        {
            if (existingEmails.Contains(email)) continue;

            var u = CreateUser(hasher, email, name, ClinicRoles.Doctor, "Doctor123!");
            db.Users.Add(u);

            var sp = existingSpecialties[specSlug];
            var doc = Doctor.Create(u.Id, sp.Id, name, nameAr, bio, room, fee, exp, rating, reviews, bioAr: bioAr);
            db.Doctors.Add(doc);
            addedDoctors.Add(doc);

            foreach (DayOfWeek day in Enum.GetValues<DayOfWeek>())
            {
                var isWork = day is not (DayOfWeek.Friday or DayOfWeek.Saturday);
                db.DoctorSchedules.Add(DoctorSchedule.Create(doc.Id, day, new TimeOnly(9, 0), new TimeOnly(17, 0), 30, isWork));
            }
        }

        await db.SaveChangesAsync();

        // 4. Seed varied sample appointments across distinct patients ONLY when Appointments table is empty
        if (!await db.Appointments.AnyAsync())
        {
            var allPatients = await db.Users
                .Where(u => u.Role == ClinicRoles.Patient)
                .OrderBy(u => u.Email)
                .ToListAsync();
            var allDoctors = await db.Doctors
                .OrderBy(d => d.FullName)
                .ToListAsync();

            if (allPatients.Count > 0 && allDoctors.Count >= 4)
            {
                var nextWorkday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
                while (nextWorkday.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
                {
                    nextWorkday = nextWorkday.AddDays(1);
                }

                var sampleBookings = new[]
                {
                    (0, 0, new TimeOnly(10, 0), "Annual cardiac checkup"),
                    (1, 1, new TimeOnly(11, 0), "Migraine follow-up"),
                    (2, 2, new TimeOnly(12, 30), "Skin allergy consultation"),
                    (3, 3, new TimeOnly(13, 0), "Routine wellness screening")
                };

                foreach (var (pIdx, dIdx, time, reason) in sampleBookings)
                {
                    var pat = allPatients[pIdx % allPatients.Count];
                    var doc = allDoctors[dIdx % allDoctors.Count];
                    var start = new DateTimeOffset(nextWorkday.ToDateTime(time), TimeSpan.Zero);
                    db.Appointments.Add(Appointment.Create(pat.Id, doc.Id, start, 30, reason));
                }

                await db.SaveChangesAsync();
            }
        }
    }

    private static User CreateUser(IPasswordHasher<User> hasher, string email, string fullName, string role, string password)
    {
        var temp = User.Create(email, fullName, role);
        var hash = hasher.HashPassword(temp, password);
        return User.Create(email, fullName, role, hash);
    }
}
