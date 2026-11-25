#nullable disable // Legacy domain models and repository null contracts.
using System;
using System.Collections.Generic;
using PortableKiosk.Core.Data.Repositories;
using PortableKiosk.Core.Models;
using PortableKiosk.Shared.Security;

namespace PortableKiosk.Core.Services
{
    public class StaffAccountService(StaffAccountRepository staffAccountRepository)
    {

        public int AddAdmin(
            StaffAccount account,
            string plainTextPassword)
        {
            return staffAccountRepository.AddAdmin(
                account,
                plainTextPassword);
        }

        public int AddCrew(
            StaffAccount account,
            string plainTextPassword)
        {
            return staffAccountRepository.AddCrew(
                account,
                plainTextPassword);
        }

        public StaffAccount GetByID(int staffAccountID)
        {
            return staffAccountRepository.GetByID(staffAccountID);
        }

        public List<StaffAccount> GetAll()
        {
            return staffAccountRepository.GetAll();
        }

        public bool Update(StaffAccount account)
        {
            return staffAccountRepository.Update(account);
        }

        public bool Delete(int staffAccountID)
        {
            return staffAccountRepository.Delete(staffAccountID);
        }

        public StaffAccount Authenticate(
            string email,
            string plainTextPassword)
        {
            StaffAccount staff =
                staffAccountRepository.GetByEmail(email);

            if (staff == null ||
                !staff.IsActive ||
                !IsSupportedRole(staff.StaffRole) ||
                !PasswordHasher.Verify(
                    plainTextPassword,
                    staff.PasswordSalt,
                    staff.PasswordHash,
                    staff.PasswordIterations))
            {
                return null;
            }

            return staff;
        }

        private static bool IsSupportedRole(string staffRole)
        {
            return string.Equals(
                    staffRole,
                    "ADMIN",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    staffRole,
                    "CREW",
                    StringComparison.OrdinalIgnoreCase);
        }
    }
}
