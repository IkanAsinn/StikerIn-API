namespace StikerinApi.Models.Constants;

/// <summary>
/// Stored procedure names. In PostgreSQL these are implemented as functions and executed through
/// Npgsql's stored procedure compatibility mode (enabled in Program.cs), which turns
/// CommandType.StoredProcedure into "SELECT * FROM function(...)".
/// </summary>
public static class StoredProcedures
{
    public static class Products
    {
        public const string GetAll = "public.sp_products_get_all";
        public const string GetById = "public.sp_products_get_by_id";
        public const string GetByName = "public.sp_products_get_by_name";
        public const string Create = "public.sp_products_create";
        public const string Update = "public.sp_products_update";
        public const string Delete = "public.sp_products_delete";
    }
}
