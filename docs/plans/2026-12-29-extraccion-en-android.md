# DAN-71 · Plan

1. `native/spc`: compilar la biblioteca para Android arm64. Se verifica que dos compilaciones den el mismo archivo, que las de Linux y Windows no cambien y que esté alineada a 16 KB.
2. `Fe4.Extraction.csproj` y `tools/release.py`: una biblioteca por plataforma. Se verifica mirando el APK y los dos ZIP, y con `tools/test_release.py`.
3. `Rom.cs`, `SupportedRoms.cs` y `Extraction.cs`: abrir una ROM desde memoria. Se verifica con `RomTests`.
4. `DataInstallation.cs`: borrar lo que quedó de una extracción cortada y reconocer el disco lleno. Se verifica con `DataInstallationTests`.
5. `RomSetup.cs` y `Main.cs`: el selector de Android. Se verifica con `CheckPhoneRomScreen`, y que la pantalla de escritorio siga idéntica a `tools/rom_screen.png` con `tools/open_package.py`.
6. En el Galaxy S23, por USB:
   - elegir una ROM incorrecta, y luego las correctas en ZIP y en `.smc`;
   - cerrar el juego a mitad de la extracción, abrirlo y repetir;
   - pasar a otra app y apagar la pantalla a mitad de la extracción;
   - medir tiempo, memoria y espacio, y si la pantalla se congela;
   - comparar cada archivo con los del computador.

   El resultado va en `docs/PRUEBAS.md`.
