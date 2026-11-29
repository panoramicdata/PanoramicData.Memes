#include <jxl/encode.h>
#include <jxl/color_encoding.h>
#include <array>
#include <cstdint>
#include <vector>

struct Animation {
	JxlEncoder* encoder = nullptr;
	JxlEncoderFrameSettings* settings = nullptr;
	std::vector<uint8_t> output;
	size_t frame_bytes = 0;
	bool failed = false;
	bool closed = false;
	~Animation() { if (encoder) JxlEncoderDestroy(encoder); }
};

static bool drain(Animation* animation) {
	std::array<uint8_t, 65536> buffer{};
	JxlEncoderStatus status;
	do {
		uint8_t* next = buffer.data();
		size_t available = buffer.size();
		status = JxlEncoderProcessOutput(animation->encoder, &next, &available);
		animation->output.insert(animation->output.end(), buffer.begin(), buffer.begin() + (buffer.size() - available));
	} while (status == JXL_ENC_NEED_MORE_OUTPUT);
	animation->failed = status != JXL_ENC_SUCCESS;
	return !animation->failed;
}

extern "C" {

Animation* jxl_create(uint32_t width, uint32_t height, uint32_t ticks_per_second, int quality) {
	if (width == 0 || height == 0 || width > 1920 || height > 8192 || ticks_per_second == 0 || quality < 1 || quality > 100) return nullptr;
	auto* animation = new Animation();
	animation->encoder = JxlEncoderCreate(nullptr);
	if (!animation->encoder) { delete animation; return nullptr; }
	JxlBasicInfo info;
	JxlEncoderInitBasicInfo(&info);
	info.xsize = width;
	info.ysize = height;
	info.bits_per_sample = 8;
	info.num_color_channels = 3;
	info.num_extra_channels = 1;
	info.alpha_bits = 8;
	info.uses_original_profile = quality == 100 ? JXL_TRUE : JXL_FALSE;
	info.have_animation = JXL_TRUE;
	info.animation.tps_numerator = ticks_per_second;
	info.animation.tps_denominator = 1;
	info.animation.num_loops = 0;
	JxlColorEncoding color;
	JxlColorEncodingSetToSRGB(&color, JXL_FALSE);
	if (JxlEncoderSetBasicInfo(animation->encoder, &info) != JXL_ENC_SUCCESS || JxlEncoderSetColorEncoding(animation->encoder, &color) != JXL_ENC_SUCCESS) {
		delete animation;
		return nullptr;
	}
	animation->settings = JxlEncoderFrameSettingsCreate(animation->encoder, nullptr);
	if (!animation->settings) { delete animation; return nullptr; }
	const float distance = quality == 100 ? 0.0f : 0.1f + static_cast<float>(100 - quality) * 0.09f;
	if (JxlEncoderSetFrameDistance(animation->settings, distance) != JXL_ENC_SUCCESS || JxlEncoderSetFrameLossless(animation->settings, quality == 100 ? JXL_TRUE : JXL_FALSE) != JXL_ENC_SUCCESS || JxlEncoderFrameSettingsSetOption(animation->settings, JXL_ENC_FRAME_SETTING_EFFORT, 3) != JXL_ENC_SUCCESS) {
		delete animation;
		return nullptr;
	}
	animation->frame_bytes = static_cast<size_t>(width) * height * 4;
	return animation;
}

int jxl_add(Animation* animation, const uint8_t* pixels, size_t length, uint32_t duration, int last) {
	if (!animation || animation->failed || animation->closed || !pixels || length != animation->frame_bytes || duration == 0) return 0;
	JxlFrameHeader header;
	JxlEncoderInitFrameHeader(&header);
	header.duration = duration;
	JxlPixelFormat format = {4, JXL_TYPE_UINT8, JXL_NATIVE_ENDIAN, 0};
	if (JxlEncoderSetFrameHeader(animation->settings, &header) != JXL_ENC_SUCCESS || JxlEncoderAddImageFrame(animation->settings, &format, pixels, length) != JXL_ENC_SUCCESS) {
		animation->failed = true;
		return 0;
	}
	if (last) {
		JxlEncoderCloseInput(animation->encoder);
		animation->closed = true;
	}
	return drain(animation) ? 1 : 0;
}

int jxl_finish(Animation* animation) {
	if (!animation || animation->failed || !animation->closed) return 0;
	return drain(animation) ? 1 : 0;
}

size_t jxl_size(Animation* animation) { return animation ? animation->output.size() : 0; }
const uint8_t* jxl_data(Animation* animation) { return animation ? animation->output.data() : nullptr; }
void jxl_destroy(Animation* animation) { delete animation; }

}
