using System.Security.Cryptography;

namespace IntegrationHub.Application.Commands.Usuarios;

// Senha com troca obrigatória no primeiro login: 16 caracteres, ao menos um de cada classe e sem os que se confundem
// na leitura (0 O o 1 l I), cerca de 95 bits.
public static class SenhaTemporariaHelper
{
    private const int Tamanho = 16;
    private const string Maiusculas = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Minusculas = "abcdefghijkmnpqrstuvwxyz";
    private const string Digitos = "23456789";
    private const string Simbolos = "!@#$%&*-_=+?";
    private const string Alfabeto = Maiusculas + Minusculas + Digitos + Simbolos;

    public static string Gerar()
    {
        char[] senha =
        [
            .. RandomNumberGenerator.GetItems<char>(Maiusculas, 1),
            .. RandomNumberGenerator.GetItems<char>(Minusculas, 1),
            .. RandomNumberGenerator.GetItems<char>(Digitos, 1),
            .. RandomNumberGenerator.GetItems<char>(Simbolos, 1),
            .. RandomNumberGenerator.GetItems<char>(Alfabeto, Tamanho - 4)
        ];
        RandomNumberGenerator.Shuffle<char>(senha);

        return new string(senha);
    }
}
