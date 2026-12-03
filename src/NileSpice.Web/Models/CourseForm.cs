using System.ComponentModel.DataAnnotations;
using NileSpice.Application.Menu;
using NileSpice.Domain.Common;
using NileSpice.Domain.Dishes;

namespace NileSpice.Web.Models;

public sealed class CourseForm
{
    [Required(ErrorMessage = "Enter the course name in English")]
    [StringLength(Course.MaxNameLength, ErrorMessage = "Use at most {1} characters")]
    public string NameEn { get; set; } = "";

    [StringLength(Course.MaxNameLength, ErrorMessage = "Use at most {1} characters")]
    public string? NameAr { get; set; }

    public LocalizedText ToName() => new(NameEn, NameAr);
}

public sealed record CoursesPage(IReadOnlyList<CourseDto> List, CourseForm Form);
