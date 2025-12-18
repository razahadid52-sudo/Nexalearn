using System.ComponentModel.DataAnnotations;

namespace Nexalearn.Models;

public class Role
{
    [Key]
    public int RoleId { get; set; }

    [Required]
    [MaxLength(50)]
    public string RoleName { get; set; } = string.Empty; // Admin, User

    public ICollection<User> Users { get; set; } = new List<User>();
}

