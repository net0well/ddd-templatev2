using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Persistence.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IntegrationHub.Persistence.Configurations;

// Só de inserção: sem coluna de versão. Enums como texto, para o registro continuar legível e não depender da ordem.
public sealed class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
    {
        builder.ToTable(SchemaHelper.RegistrosAuditoria, SchemaHelper.SchemaAplicacao);
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Acao).HasConversion<string>().HasMaxLength(40);
        builder.Property(r => r.Objeto).HasConversion<string>().HasMaxLength(40);
        // Nomes e e-mail no máximo que o Keycloak aceita: nome e sobrenome com até 255 cada (mais o espaço), e-mail com até 255.
        builder.Property(r => r.AutorId).HasMaxLength(64);
        builder.Property(r => r.AutorNome).HasMaxLength(511);
        builder.Property(r => r.AlvoId).HasMaxLength(64);
        builder.Property(r => r.AlvoNome).HasMaxLength(511);
        builder.Property(r => r.AlvoEmail).HasMaxLength(255);
        builder.Property(r => r.Resultado).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.CamposAlterados).HasColumnType("text[]");
        builder.Property(r => r.Perfil).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.TraceId).HasMaxLength(32);

        // A lista vem do mais recente (e do período); o filtro por ação usa o segundo índice.
        builder.HasIndex(r => r.Quando);
        builder.HasIndex(r => new { r.Acao, r.Quando });
    }
}
