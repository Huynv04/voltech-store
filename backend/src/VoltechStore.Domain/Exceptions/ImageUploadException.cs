namespace VoltechStore.Domain.Exceptions;

public sealed class ImageUploadException(string message) : Exception(message);
