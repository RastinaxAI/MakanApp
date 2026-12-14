using MakanApp.Application.Organization;
using MakanApp.Domain.Academic;
using MakanApp.Domain.Organization;
using Xunit;
using School = MakanApp.Domain.Organization.Organization;

namespace MakanApp.UnitTests.Academic;

public sealed class AcademyLifecycleDomainTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AcademyCatalogEditsValidateBeforeChangingClosedOrArchivedData()
    {
        var date = DateOnly.FromDateTime(Now);
        var period = AcademicPeriod.Create(Guid.NewGuid(), "ترم", date, date.AddDays(40), Now);
        Assert.Throws<ArgumentException>(() => period.UpdateDetails("اصلاح", date, date, "شرح"));
        Assert.Equal("ترم", period.Title);
        period.Close();
        Assert.Throws<InvalidOperationException>(() => period.UpdateDetails("اصلاح", date, date.AddDays(8), null));
        var course = Course.Create(period.OrganizationId, "درس", Now, "شرح اولیه");
        course.UpdateDetails("درس تازه", " شرح ");
        Assert.Equal("شرح", course.Description);
        course.Archive();
        Assert.Throws<InvalidOperationException>(() => course.UpdateDetails("ناسازگار", null));
        Assert.Equal("درس تازه", course.Title);
    }

    [Fact]
    public void AcademySettingsValidateAllFieldsAndNoChangeKeepsTimestamp()
    {
        var school = School.Create("آموزشگاه", Now);
        Assert.Throws<ArgumentException>(() => school.UpdateSettings("نام تازه", null, null, null, new string('x', 501), Now));
        Assert.Equal("آموزشگاه", school.Name);
        Assert.Null(school.SettingsUpdatedAtUtc);
        Assert.Equal(new[] { "Name", "Rules" }, school.UpdateSettings(" نام تازه ", null, " قواعد ", null, null, Now));
        Assert.Empty(school.UpdateSettings("نام تازه", null, "قواعد", null, null, Now.AddMinutes(1)));
        Assert.Equal(Now, school.SettingsUpdatedAtUtc);
        school.Suspend();
        Assert.Throws<InvalidOperationException>(() => school.UpdateSettings("نام", null, null, null, null, Now.AddMinutes(2)));
    }

    [Fact]
    public void AcademyLocationChangeAdvancesExistingPublicationRevisionOnce()
    {
        var session = Session.CreateScheduled(Guid.NewGuid(), Guid.NewGuid(), "جلسه", Now.AddHours(1), Now.AddHours(2),
            "UTC", "https://example.invalid", Now, physicalLocation: " اتاق ");
        Assert.Equal("اتاق", session.PhysicalLocation);
        Assert.Equal(1, session.ActivityRevision);
        session.Update(session.Title, session.StartUtc, session.EndUtc, session.TimeZoneId, session.MeetingUrl, Now, "اتاق ۲");
        Assert.Equal(2, session.ActivityRevision);
        Assert.Throws<ArgumentException>(() => session.Update(session.Title, session.StartUtc, session.EndUtc, session.TimeZoneId,
            session.MeetingUrl, Now, "اتاق \n گزینه"));
        Assert.Equal("اتاق ۲", session.PhysicalLocation);
        Assert.Equal(2, session.ActivityRevision);
    }

    [Fact]
    public void AcademyCsvHandlesBomEscapedQuotesAndNormalizesDuplicatePhone()
    {
        var one = Guid.NewGuid();
        var two = Guid.NewGuid();
        var bytes = System.Text.Encoding.UTF8.GetBytes($"﻿clientRowId,firstName,lastName,phone,role\r\n{one},\"علی,رضا\",\"خانواده \"\"نمونه\"\"\",۰۹۱۲۰۰۰۰۰۰۰,Student\r\n{two},نام,نمونه,+989120000000,Teacher");
        var rows = SchoolPeopleCsv.Read(bytes);
        Assert.Equal(2, rows.Count);
        Assert.Equal("علی,رضا", rows[0].FirstName);
        Assert.Equal("خانواده \"نمونه\"", rows[0].LastName);
        Assert.Equal("+989120000000", rows[0].Phone);
        Assert.Equal(SchoolImportErrorCodes.DuplicateRow, rows[1].Error);
    }

    [Fact]
    public void AcademyCsvRejectsMalformedUtf8AndDisallowsFormulaCells()
    {
        Assert.Equal(SchoolImportErrorCodes.InvalidFile, Assert.Throws<OrganizationException>(() => SchoolPeopleCsv.Read([0xC0, 0xAF])).Code);
        var bytes = System.Text.Encoding.UTF8.GetBytes($"clientRowId,firstName,lastName,phone,role\n{Guid.NewGuid()},=ندارد,نمونه,,Teacher");
        Assert.Equal(SchoolImportErrorCodes.InvalidRow, Assert.Single(SchoolPeopleCsv.Read(bytes)).Error);
    }
}
