#nullable disable // Legacy domain models and repository null contracts.
namespace PortableKiosk.Core.Models
{
    public class Category
    {
        public Category()
        {
            IsAvailable = true;
        }

        public int CategoryID { get; set; }

        public string CategoryName { get; set; }

        public bool IsAvailable { get; set; }
    }
}
