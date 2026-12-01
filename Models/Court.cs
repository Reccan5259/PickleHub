using System.ComponentModel.DataAnnotations;

namespace PickleHub.Models;

// A pickleball court that players can reserve.
public class Court
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    // Price for one hour, in whole Philippine pesos (₱).
    public int HourlyRate { get; set; } = 300;
}