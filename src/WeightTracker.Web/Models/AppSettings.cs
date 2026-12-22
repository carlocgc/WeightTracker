using System.ComponentModel.DataAnnotations;

namespace WeightTracker.Web.Models;

public sealed class AppSettings : IUserOwned
{
    public int UserId { get; set; }

    public User? User { get; set; }

    [StringLength(2)]
    public string DisplayUnit { get; set; } = "kg";

    public decimal? GoalWeightKg { get; set; }

    public decimal? HeightCm { get; set; }

    public DayOfWeek WeekStartsOn { get; set; } = DayOfWeek.Monday;

    [StringLength(100)]
    public string TimeZoneId { get; set; } = TimeZoneInfo.Local.Id;

    [StringLength(10)]
    public string Theme { get; set; } = "dark";
}
