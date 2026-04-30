using System.ComponentModel.DataAnnotations;

namespace UserManagementAPI.Dtos
{
    // Partial update DTO: any property left null will be ignored by the controller.
    public class UpdateUserDto
    {
        // Nullable so clients can omit fields they don't want to change.
        [MinLength(1, ErrorMessage = "FirstName cannot be empty when provided")]
        public string? FirstName { get; set; }

        [MinLength(1, ErrorMessage = "LastName cannot be empty when provided")]
        public string? LastName { get; set; }

        [EmailAddress(ErrorMessage = "Email must be a valid email address when provided")]
        [RegularExpression("^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\\.[A-Za-z]{2,}$", ErrorMessage = "Email must include a valid domain suffix (e.g. .com) when provided")]
        public string? Email { get; set; }
    }
}
