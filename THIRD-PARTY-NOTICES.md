# Third-party notices

Gaugely is distributed under the MIT license (see `LICENSE`). It includes the following
third-party material.

## RateTray

Gaugely is a fork of RateTray, https://github.com/nowrap/rate-tray. The original copyright and
permission notice is the one in `LICENSE`:

    Copyright (c) 2026 nowrap

## lobe-icons

The service logos under `src/RateTray/Logos/` are PNG renderings of SVGs from
https://github.com/lobehub/lobe-icons (`@lobehub/icons-static-svg` 1.95.0).

    MIT License
    
    Copyright (c) 2023 LobeHub
    
    Permission is hereby granted, free of charge, to any person obtaining a copy
    of this software and associated documentation files (the "Software"), to deal
    in the Software without restriction, including without limitation the rights
    to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    copies of the Software, and to permit persons to whom the Software is
    furnished to do so, subject to the following conditions:
    
    The above copyright notice and this permission notice shall be included in all
    copies or substantial portions of the Software.
    
    THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
    SOFTWARE.

## Trademarks

Anthropic, Claude, OpenAI, Codex, Google, Gemini, Antigravity, Kimi, Moonshot AI, Z.ai, Zhipu AI, OpenRouter, DeepSeek and Experiential Labs are
trademarks of their respective owners.
Each mark is used only to identify the service whose usage Gaugely displays. Gaugely is not
affiliated with, sponsored or endorsed by any of them.

## Whisper.net and whisper.cpp

Whisper.net (MIT), https://github.com/sandrohanea/whisper.net, wraps whisper.cpp
(MIT), https://github.com/ggml-org/whisper.cpp. Gaugely distributes the CPU runtime
through NuGet. Optional model files are downloaded only after a user click from
https://huggingface.co/ggerganov/whisper.cpp and remain licensed by their respective
rights holders. The application checks each model's SHA-256 before activation.
