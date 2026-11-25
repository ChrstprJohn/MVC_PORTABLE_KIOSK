#nullable disable // Legacy domain models and repository null contracts.
namespace PortableKiosk.Core.Models
{
    public class Product
    {
        public Product()
        {
            IsAvailable = true;
        }

        public int ProductID { get; set; }

        public int CategoryID { get; set; }

        public string ProductName { get; set; }

        public string ProductDescription { get; set; }

        public bool IsAvailable { get; set; }

        // Used when displaying products.
        // This value comes from the Categories table.
        public string CategoryName { get; set; }
    }
}
