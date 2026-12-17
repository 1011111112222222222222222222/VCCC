FROM https://microsoft.com AS build
WORKDIR /src
COPY . .
RUN dotnet restore "ThuMucChuaWeb/TenProjectWeb.csproj"
RUN dotnet publish "ThuMucChuaWeb/TenProjectWeb.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM https://microsoft.com AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8000
EXPOSE 8000
ENTRYPOINT ["dotnet", "VCC.Web.dll"]
