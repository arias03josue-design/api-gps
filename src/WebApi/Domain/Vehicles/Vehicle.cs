namespace WebApi.Domain.Vehicles;

internal sealed class Vehicle
{
    public const int TextMaxLength = 100;
    public const int PlateMaxLength = 16;
    public const int FirstModelYear = 1886;

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Marca { get; private set; } = string.Empty;
    public string Modelo { get; private set; } = string.Empty;
    public int Anio { get; private set; }
    public string Chapa { get; private set; } = string.Empty;

    public void Update(string marca, string modelo, int anio, string chapa)
    {
        Marca = marca;
        Modelo = modelo;
        Anio = anio;
        Chapa = chapa;
    }
}
