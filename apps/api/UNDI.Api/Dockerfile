FROM mcr.microsoft.com/dotnet/sdk:10.0

WORKDIR /app

COPY *.csproj ./
RUN dotnet restore

COPY . .

EXPOSE 5000

ENV ASPNETCORE_URLS=http://0.0.0.0:5000
ENV DOTNET_USE_POLLING_FILE_WATCHER=1

CMD ["dotnet", "run", "--no-launch-profile", "--urls", "http://0.0.0.0:5000"]
