using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionPret.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AppendOnlyAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION forbid_history_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION '% is append-only', TG_TABLE_NAME;
                END $$;

                CREATE TRIGGER audit_entries_append_only
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON audit_entries
                    FOR EACH STATEMENT EXECUTE FUNCTION forbid_history_change();

                CREATE TRIGGER scoring_policies_append_only
                    BEFORE UPDATE OR DELETE OR TRUNCATE ON scoring_policies
                    FOR EACH STATEMENT EXECUTE FUNCTION forbid_history_change();
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER audit_entries_append_only ON audit_entries;
                DROP TRIGGER scoring_policies_append_only ON scoring_policies;
                DROP FUNCTION forbid_history_change();
                """);

        }
    }
}
