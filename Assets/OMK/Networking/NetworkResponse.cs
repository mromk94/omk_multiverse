namespace OMK.Networking
{
    /// <summary>Result of a completed HTTP request.</summary>
    public readonly struct NetworkResponse
    {
        public NetworkResponse(bool success, long statusCode, string body, string error)
        {
            Success = success;
            StatusCode = statusCode;
            Body = body;
            Error = error;
        }

        public bool Success { get; }
        public long StatusCode { get; }
        public string Body { get; }
        public string Error { get; }
    }
}
