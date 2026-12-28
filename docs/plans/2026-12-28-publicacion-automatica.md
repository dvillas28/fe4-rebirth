# Plan de DAN-96

| Tarea | Archivos | Cómo se verifica |
| --- | --- | --- |
| Abrir un ZIP y reconocer la pantalla de las ROMs | `tools/open_package.py`, `tools/rom_screen.png` | `tools/test_open_package.py`: pantallas dibujadas, y un paquete real roto de tres formas. |
| Publicar sin dejar nada a medias | `tools/publish_release.py` | `tools/test_publish_release.py`, con un GitHub simulado: tag existente, fallos en cada paso, dos integraciones, borradores ajenos y *pre-release*. |
| Armar, abrir y publicar en GitHub | `.github/workflows/release.yml` | El PR hace todo menos publicar. El trabajo que publica se ejecuta de verdad en un repositorio privado temporal con archivos de relleno. |
| Correr esas pruebas en cada PR | `.github/workflows/ci.yml` | CI del PR. |
| Explicar el proceso | `AGENTS.md`, `docs/guide/releases.md` | El autor aprobó el texto de *Versiones*. |

La primera versión real es la que comprueba juntos el armado y la publicación.
