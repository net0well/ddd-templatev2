namespace IntegrationHub.Web.Status;

// O status só vem quando a situação é Ok; VerificadoEm é a hora (UTC) em que o Web terminou a consulta.
public sealed record ResultadoConsulta(SituacaoConsulta Situacao, StatusDto? Status, DateTimeOffset VerificadoEm);
