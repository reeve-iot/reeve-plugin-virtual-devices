FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d AS build
WORKDIR /src
COPY nuget.config Directory.Build.props Directory.Build.targets ./
COPY tools/third-party-notices/ tools/third-party-notices/
COPY adapters/VirtualDevices.App/ adapters/VirtualDevices.App/
RUN dotnet publish adapters/VirtualDevices.App/VirtualDevices.App.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30

ARG VERSION=dev

LABEL org.opencontainers.image.title="Reeve Virtual Devices simulator" \
      org.opencontainers.image.description="Simulated smart devices for the Reeve Virtual Devices plugin. For testing and demos only." \
      org.opencontainers.image.source="https://github.com/reeve-iot/reeve-plugin-virtual-devices" \
      org.opencontainers.image.version="${VERSION}" \
      org.opencontainers.image.licenses="MIT"

COPY LICENSE /usr/share/licenses/reeve/LICENSE

RUN --mount=type=bind,source=tools/third-party-notices/os-packages.sh,target=/tmp/os-packages.sh \
    sh /tmp/os-packages.sh /usr/share/doc/reeve/OS-PACKAGES.md

WORKDIR /app
COPY --from=build /app/publish .
RUN printf '%s\n' \
        '' \
        '## Operating system packages' \
        '' \
        'The operating system packages of this image, with their licences and the written offer' \
        'for their source code, are listed in `/usr/share/doc/reeve/OS-PACKAGES.md`.' \
        >> /app/THIRD-PARTY-NOTICES.md \
    && mkdir -p /data \
    && chown 1654:1654 /data
USER 1654
EXPOSE 5179
ENTRYPOINT ["dotnet", "VirtualDevices.App.dll"]
