namespace ServiceMitra.Services;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hashedValue);
}
