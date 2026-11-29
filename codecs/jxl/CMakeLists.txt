cmake_minimum_required(VERSION 3.20)
project(MemesJxl LANGUAGES C CXX)
set(CMAKE_CXX_STANDARD 17)
set(BUILD_SHARED_LIBS OFF CACHE BOOL "" FORCE)
set(BUILD_TESTING OFF CACHE BOOL "" FORCE)
foreach(feature TOOLS DEVTOOLS JPEGLI JPEGLI_LIBJPEG DOXYGEN MANPAGES BENCHMARK EXAMPLES FUZZERS VIEWERS PLUGINS SJPEG OPENEXR BUNDLE_LIBPNG)
  set(JPEGXL_ENABLE_${feature} OFF CACHE BOOL "" FORCE)
endforeach()
set(JPEGXL_BUNDLE_LIBPNG OFF CACHE BOOL "" FORCE)
set(JPEGXL_ENABLE_SKCMS ON CACHE BOOL "" FORCE)
set(JPEGXL_ENABLE_THREADS OFF CACHE BOOL "" FORCE)
add_subdirectory(libjxl EXCLUDE_FROM_ALL)
add_executable(encoder encoder.cpp)
target_link_libraries(encoder PRIVATE jxl)
target_compile_options(encoder PRIVATE -O3)
set_target_properties(encoder PROPERTIES SUFFIX ".js")
target_link_options(encoder PRIVATE -O3 --no-entry
  "-sMODULARIZE=1" "-sEXPORT_ES6=1" "-sENVIRONMENT=web,worker,node"
  "-sALLOW_MEMORY_GROWTH=1" "-sMAXIMUM_MEMORY=2147483648" "-sFILESYSTEM=0"
  "-sSTACK_SIZE=8388608" "-sSTACK_OVERFLOW_CHECK=2"
  "-sEXPORTED_FUNCTIONS=['_jxl_create','_jxl_add','_jxl_finish','_jxl_size','_jxl_data','_jxl_destroy','_malloc','_free']"
  "-sEXPORTED_RUNTIME_METHODS=['HEAPU8']")
add_executable(inspect inspect.cpp)
target_link_libraries(inspect PRIVATE jxl)
set_target_properties(inspect PROPERTIES SUFFIX ".js")
target_link_options(inspect PRIVATE -O3 "-sMODULARIZE=1" "-sEXPORT_ES6=1"
  "-sENVIRONMENT=node" "-sALLOW_MEMORY_GROWTH=1" "-sINVOKE_RUN=0"
  "-sSTACK_SIZE=8388608" "-sSTACK_OVERFLOW_CHECK=2"
  "-sEXPORTED_RUNTIME_METHODS=['FS','callMain']")
