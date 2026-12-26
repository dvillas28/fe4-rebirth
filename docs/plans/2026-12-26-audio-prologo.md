# DAN-122 · Comprobaciones de audio

1. Contrastar cada selección del spec con las tablas y los eventos de
   2bf7b75. Solicitar los guiones en Mesen mediante wMusicID y registrar
   la configuración del DSP y el comienzo de la secuencia cargada.
2. Ampliar AudioExtractor y native/spc/render.cpp para las cargas de fase
   y evento y los efectos del puerto 2. Comparar los registros con Mesen.
3. Medir repeticiones en el SPC y comprobar los límites de cada WAV de
   WaveWriter con las pruebas del extractor.
4. Contrastar todas las muestras con tools/compare_audio_with_disassembly.py
   y ejecutar tools/check.sh con ambas ROMs.

Con ambas ROMs enlazadas, ejecutar la extracción del README y después
`python3 tools/compare_audio_with_disassembly.py /ruta/al/desensamblado --mesen`.
El comparador arma cada carga desde los archivos del desensamblado y usa el
mismo núcleo SPC para contrastar el PCM. Mesen arranca el prólogo y solicita
cada tema por $04BA. Se comparan los volúmenes principales y de eco, EFB,
EON, EDL, ESA, FLG y los ocho coeficientes FIR. La lectura de Mesen ocurre
en el cuadro 239 de cada solicitud y la del puente a los tres segundos
del comando SPC. Son muestras de configuración, no una comparación de la
onda final ni de la trayectoria completa de los registros.

Para $21, medir EON al final de grabaciones de distinta duración dio
resultados distintos. En Mesen cambió de $FF a $7F en el cuadro 157,
volvió a $FF en el 201 y a $7F en el 224. Por eso el puente toma los
registros en un instante fijo, independiente de la longitud del WAV.

Para cada bucle, continuar la emulación una vuelta más allá del WAV.
Comparar las amplitudes absolutas acumuladas por ventanas de 1600 cuadros (50 ms)
para música y 64 para movimiento, entre el comienzo del bucle y la
continuación del controlador. Exigir una correlación de al menos 0,8 en
una vuelta completa. Este control usa el bucle
del archivo y no las constantes del extractor. Para los avisos y la
derrota, comprobar que tras el corte solo queda el residuo de amplitud 1.
