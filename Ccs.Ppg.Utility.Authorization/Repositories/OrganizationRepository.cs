namespace  Ccs.Ppg.Utility.Authorization.Repositories
{
    public class OrganizationRepository : IOrganizationRepository
    {
        public string GetOrganizationId(string intendedUserName)
        {
            //use dapper sql query to retrieve org id
            throw new NotImplementedException();
            //return  await _dataContext.User.Where(u => !u.IsDeleted && u.UserName == intendedUserName)
           //         .Select(u => u.Party.Person.Organisation.CiiOrganisationId).FirstOrDefaultAsync();
        }
    }
}