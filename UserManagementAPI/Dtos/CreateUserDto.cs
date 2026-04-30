using System.ComponentModel.DataAnnotations;

namespace UserManagementAPI.Dtos
{
    public class CreateUserDto
    {
        [Required(ErrorMessage = "FirstName is required")]
        [MinLength(1, ErrorMessage = "FirstName cannot be empty")]
        [MaxLength(100)]
        public string FirstName { get; set; } = default!;

        [Required(ErrorMessage = "LastName is required")]
        [MinLength(1, ErrorMessage = "LastName cannot be empty")]
        [MaxLength(100)]
        public string LastName { get; set; } = default!;

        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Email must be a valid email address")]
        [RegularExpression("^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\\.[A-Za-z]{2,}$", ErrorMessage = "Email must include a valid domain suffix (e.g. .com)")]
        [MaxLength(256)]
        public string Email { get; set; } = default!;

        [Required(ErrorMessage = "Password is required")]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        public string Password { get; set; } = default!;
    }
}
