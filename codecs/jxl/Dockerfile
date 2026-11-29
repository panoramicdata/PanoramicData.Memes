FROM emscripten/emsdk:4.0.10@sha256:90b757eb11fa9a0e3ce4d2d9f76d932a56018e4accc37b5a28b2783751e60eb7
WORKDIR /codec
RUN git clone --depth 1 --branch v0.13.0 https://github.com/libjxl/libjxl.git libjxl \
    && test "$(git -C libjxl rev-parse HEAD)" = 5a7da83447212fe4900fc29ce97430b881caa67e \
    && git -C libjxl submodule update --init --depth 1 third_party/brotli third_party/highway third_party/skcms
COPY CMakeLists.txt encoder.cpp inspect.cpp ./
RUN emcmake cmake -S . -B build -DCMAKE_BUILD_TYPE=Release \
    && cmake --build build --target encoder inspect -j 2 \
    && mkdir -p out/licenses \
    && cp build/encoder.js build/encoder.wasm build/inspect.js build/inspect.wasm out/ \
    && cp libjxl/LICENSE out/licenses/libjxl-LICENSE \
    && cp libjxl/third_party/brotli/LICENSE out/licenses/brotli-LICENSE \
    && cp libjxl/third_party/highway/LICENSE out/licenses/highway-LICENSE \
    && cp libjxl/third_party/skcms/LICENSE out/licenses/skcms-LICENSE \
    && git -C libjxl rev-parse HEAD > out/libjxl-commit.txt
