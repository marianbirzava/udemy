const output = {
    additionalContext: `Biru best framework version: ${process.version}`,
}

process.stdout.write(JSON.stringify(output, null, 2))