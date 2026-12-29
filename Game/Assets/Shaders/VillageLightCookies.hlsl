// Include before URP's Lighting.hlsl. Both village pipelines support cookies.
// URP clears its per-light enable bits when a view has no cookies, so the
// same fragment program can draw the street and the moonlit grove.
#if defined(SHADER_STAGE_FRAGMENT) && !defined(_LIGHT_COOKIES)
#define _LIGHT_COOKIES 1
#endif
