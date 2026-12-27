# Verificación de DAN-144

1. `NOTICE`, `licenses/`, `SPEC.md` y `README.md`: el autor aprueba el texto antes de integrar. `git diff origin/dev -- LICENSE` no muestra nada.
2. `tools/release.py`: agrega los avisos y quita DiaSymReader. `tools/test_release.py` comprueba que falle sin cada aviso o con ese archivo. Repetirlo quitando el aviso de un ZIP real y del repositorio.
3. Exportar con `tools/heavy.py python3 tools/release.py`. Arrancar el ZIP de Linux sin .NET y con una carpeta de usuario propia, y el de Windows en Wine como primera señal.
4. El autor abre el ZIP de Windows en un equipo sin .NET.
5. `tools/check.sh` y revisión.
