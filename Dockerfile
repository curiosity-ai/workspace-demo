FROM mcr.microsoft.com/dotnet/sdk:10.0

ENV PATH="${PATH}:/root/.dotnet/tools"

RUN apt-get update \
  && apt-get install -y --no-install-recommends curl ca-certificates \
  && rm -rf /var/lib/apt/lists/*

RUN dotnet tool install --global h5-compiler \
  && dotnet tool install --global Curiosity.CLI

WORKDIR /workspace

CMD ["bash"]
