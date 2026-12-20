# The PowerShell types of Library. Its other types are C#, in Types/, which Library.Types.psm1 loads first.

class Failure : Exception {
    Failure([string] $message) {
        throw [System.NotImplementedException]::new()
    }
}
