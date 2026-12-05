// Implemented in JavaScript by fakepkg/buildTransitive/answer.lib.js (an emscripten --js-library).
extern int js_answer(void);

int native_answer(void)
{
    return js_answer() + 1;
}
