#include <jxl/decode.h>
#include <cstdint>
#include <fstream>
#include <iostream>
#include <iterator>
#include <memory>
#include <vector>

struct Decoded {
	JxlBasicInfo info{};
	JxlFrameHeader frame{};
	std::vector<uint8_t> pixels;
	std::vector<uint8_t> colors;
	uint64_t duration = 0;
	int frames = 0;
};

static bool allocate_image(JxlDecoder* decoder, Decoded& decoded) {
	JxlPixelFormat format = {4, JXL_TYPE_UINT8, JXL_NATIVE_ENDIAN, 0};
	size_t size = 0;
	if (JxlDecoderImageOutBufferSize(decoder, &format, &size) != JXL_DEC_SUCCESS) return false;
	decoded.pixels.resize(size);
	return JxlDecoderSetImageOutBuffer(decoder, &format, decoded.pixels.data(), size) == JXL_DEC_SUCCESS;
}

static int decode_step(JxlDecoder* decoder, Decoded& decoded) {
		switch (JxlDecoderProcessInput(decoder)) {
			case JXL_DEC_BASIC_INFO:
				return JxlDecoderGetBasicInfo(decoder, &decoded.info) == JXL_DEC_SUCCESS;
			case JXL_DEC_FRAME:
				return JxlDecoderGetFrameHeader(decoder, &decoded.frame) == JXL_DEC_SUCCESS;
			case JXL_DEC_NEED_IMAGE_OUT_BUFFER:
				return allocate_image(decoder, decoded);
			case JXL_DEC_FULL_IMAGE:
				decoded.frames++;
				decoded.duration += decoded.frame.duration;
				decoded.colors.insert(decoded.colors.end(), decoded.pixels.begin(), decoded.pixels.begin() + 3);
				return 1;
			case JXL_DEC_SUCCESS: return 2;
			default: return 0;
		}
	}

static bool inspect(JxlDecoder* decoder, Decoded& decoded) {
	int state = 1;
	while (state == 1) {
		state = decode_step(decoder, decoded);
	}
	return state == 2;
}

int main(int argc, char** argv) {
	if (argc != 2) return 1;
	std::ifstream input(argv[1], std::ios::binary);
	std::vector<uint8_t> bytes((std::istreambuf_iterator<char>(input)), {});
	std::unique_ptr<JxlDecoder, decltype(&JxlDecoderDestroy)> decoder(JxlDecoderCreate(nullptr), JxlDecoderDestroy);
	if (!decoder || bytes.empty()) return 1;
	JxlDecoderSubscribeEvents(decoder.get(), JXL_DEC_BASIC_INFO | JXL_DEC_FRAME | JXL_DEC_FULL_IMAGE);
	JxlDecoderSetInput(decoder.get(), bytes.data(), bytes.size());
	JxlDecoderCloseInput(decoder.get());
	Decoded decoded;
	if (!inspect(decoder.get(), decoded)) return 1;
	std::cout << "{\"width\":" << decoded.info.xsize << ",\"height\":" << decoded.info.ysize
		<< ",\"frames\":" << decoded.frames << ",\"durationTicks\":" << decoded.duration
		<< ",\"ticksPerSecond\":" << decoded.info.animation.tps_numerator
		<< ",\"loopCount\":" << decoded.info.animation.num_loops << ",\"colors\":[";
	for (size_t i = 0; i < decoded.colors.size(); i++) {
		if (i != 0) std::cout << ',';
		std::cout << static_cast<int>(decoded.colors[i]);
	}
	std::cout << "]}" << std::endl;
	return 0;
}
