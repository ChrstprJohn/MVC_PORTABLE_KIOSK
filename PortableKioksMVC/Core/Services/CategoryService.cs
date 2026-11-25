#nullable disable // Legacy domain models and repository null contracts.
using System.Collections.Generic;
using PortableKiosk.Core.Data.Repositories;
using PortableKiosk.Core.Models;

namespace PortableKiosk.Core.Services
{
    public class CategoryService(CategoryRepository categoryRepository)
    {

        public int Add(Category category)
        {
            return categoryRepository.Add(category);
        }

        public Category GetByID(int categoryID)
        {
            return categoryRepository.GetByID(categoryID);
        }

        public List<Category> GetAll()
        {
            return categoryRepository.GetAll();
        }

        public List<Category> GetAvailable()
        {
            return categoryRepository.GetAvailable();
        }

        public bool Update(Category category)
        {
            return categoryRepository.Update(category);
        }

        public bool Delete(int categoryID)
        {
            return categoryRepository.Delete(categoryID);
        }
    }
}
