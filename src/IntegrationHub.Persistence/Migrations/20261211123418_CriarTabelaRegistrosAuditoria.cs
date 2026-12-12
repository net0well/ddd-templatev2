using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IntegrationHub.Persistence.Migrations;

/// <inheritdoc />
public partial class CriarTabelaRegistrosAuditoria : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "integrationhub");

        migrationBuilder.CreateTable(
            name: "registros_auditoria",
            schema: "integrationhub",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                quando = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                acao = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                objeto = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                autor_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                autor_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                alvo_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                alvo_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                alvo_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                campos_alterados = table.Column<string[]>(type: "text[]", nullable: false),
                perfil = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                trace_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_registros_auditoria", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_registros_auditoria_acao_quando",
            schema: "integrationhub",
            table: "registros_auditoria",
            columns: new[] { "acao", "quando" });

        migrationBuilder.CreateIndex(
            name: "ix_registros_auditoria_quando",
            schema: "integrationhub",
            table: "registros_auditoria",
            column: "quando");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "registros_auditoria",
            schema: "integrationhub");
    }
}
