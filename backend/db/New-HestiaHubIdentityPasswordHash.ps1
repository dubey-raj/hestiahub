[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [SecureString]$Password
)

if (-not $Password) {
    $Password = Read-Host 'Password to hash' -AsSecureString
}

$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Password)
try {
    $plainText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if ([string]::IsNullOrWhiteSpace($plainText)) {
        throw 'A non-empty password is required.'
    }

    $salt = New-Object byte[] 16
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $passwordBytes = [Text.Encoding]::UTF8.GetBytes($plainText)
    try {
        $rng.GetBytes($salt)
        $hmac = [Security.Cryptography.HMACSHA512]::new($passwordBytes)
        try {
            $block = New-Object byte[] 20
            [Array]::Copy($salt, $block, $salt.Length)
            $block[19] = 1
            $current = $hmac.ComputeHash($block)
            $subkey = New-Object byte[] 32
            [Array]::Copy($current, $subkey, $subkey.Length)

            for ($iteration = 1; $iteration -lt 100000; $iteration++) {
                $current = $hmac.ComputeHash($current)
                for ($index = 0; $index -lt $subkey.Length; $index++) {
                    $subkey[$index] = $subkey[$index] -bxor $current[$index]
                }
            }
        }
        finally {
            if ($null -ne $hmac) {
                $hmac.Dispose()
            }
            [Array]::Clear($passwordBytes, 0, $passwordBytes.Length)
        }
    }
    finally {
        $rng.Dispose()
    }

    $hash = New-Object byte[] (13 + $salt.Length + $subkey.Length)
    $hash[0] = 0x01
    $hash[1] = 0x00
    $hash[2] = 0x00
    $hash[3] = 0x00
    $hash[4] = 0x02
    $hash[5] = 0x00
    $hash[6] = 0x01
    $hash[7] = 0x86
    $hash[8] = 0xA0
    $hash[9] = 0x00
    $hash[10] = 0x00
    $hash[11] = 0x00
    $hash[12] = 0x10
    [Array]::Copy($salt, 0, $hash, 13, $salt.Length)
    [Array]::Copy($subkey, 0, $hash, 13 + $salt.Length, $subkey.Length)

    [Convert]::ToBase64String($hash)
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
}
