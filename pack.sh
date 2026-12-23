#!/bin/sh
# builds the release zip and its checksum
cd "$(dirname "$0")/src" && dotnet build -c Release -o ../build && cd .. && mkdir -p dist && cp build/ShowMe.exe README.md LICENSE NOTICE dist/ && cd dist && python -c "import zipfile;z=zipfile.ZipFile('ShowMe.zip','w',zipfile.ZIP_DEFLATED);[z.write(f) for f in('ShowMe.exe','README.md','LICENSE','NOTICE')]" && sha256sum ShowMe.zip > ShowMe.zip.sha256 && rm ShowMe.exe README.md LICENSE NOTICE && cat ShowMe.zip.sha256
