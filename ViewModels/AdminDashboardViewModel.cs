namespace VictimStatistics.ViewModels
{
    /// <summary>
    /// ViewModel الرئيسي للوحة قيادة الأدمن
    /// يحمل بيانات KPI والرسوم البيانية
    /// </summary>
    public class AdminDashboardViewModel
    {
        // ── KPI Cards ─────────────────────────────────────
        public int TotalRegistered { get; set; }
        public int TotalMartyrs { get; set; }
        public int TotalMissing { get; set; }
        public int TotalPrisoners { get; set; }
        public int Last24HoursCount { get; set; }

        // ── Chart 2: الفئات العمرية ────────────────────────
        public int AgeUnder18 { get; set; }
        public int Age18To60 { get; set; }
        public int AgeOver60 { get; set; }

        // ── Chart 3: توزيع الجنس ──────────────────────────
        public int MaleCount { get; set; }
        public int FemaleCount { get; set; }

        // ── Chart 4: التسجيل آخر 7 أيام ──────────────────
        public List<int> Last7DaysData { get; set; } = new();
        public List<string> Last7DaysLabels { get; set; } = new();
    }

    /// <summary>
    /// صف واحد في جدول إدارة الحالات (يُعاد كـ JSON في AJAX)
    /// </summary>
    public class CaseRowViewModel
    {
        public int VictimId { get; set; }
        public string NationalId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string CaseType { get; set; } = string.Empty; // نص عربي للعرض
        public string CaseTypeKey { get; set; } = string.Empty; // enum key للـ badge class
        public string Address { get; set; } = string.Empty;
        public string MaritalStatus { get; set; } = string.Empty;
        public string RecordedAt { get; set; } = string.Empty;
    }
}
