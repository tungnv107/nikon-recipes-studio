<img src="src/ZfRecipe/Branding/app-icon.png" width="96" height="96" alt="Biểu tượng Zf Recipe Studio">

# Zf Recipe Studio 0.2.3

Thử 353 recipe trên ảnh của bạn, so sánh trước và sau khi chỉnh màu, rồi xuất Picture Control `.NP3` cho Nikon Zf. Ứng dụng chạy trên Windows và macOS, có giao diện tiếng Anh và thư viện recipe dùng được ngoại tuyến.

## Tải Zf Recipe Studio v0.2.3

| Máy tính | Tải từ GitHub Release |
| --- | --- |
| Windows x64 | [Tải bộ cài Windows (.exe)](https://github.com/tungnv107/nikon-recipes-studio/releases/download/v0.2.3/ZfRecipeStudio-win-x64-Setup.exe) |
| Mac Apple Silicon (chip dòng M) | [Tải bản thử nghiệm Apple Silicon (.zip)](https://github.com/tungnv107/nikon-recipes-studio/releases/download/v0.2.3/ZfRecipeStudio-0.2.3-osx-arm64.zip) |
| Mac Intel | [Tải bản Intel (.zip)](https://github.com/tungnv107/nikon-recipes-studio/releases/download/v0.2.3/ZfRecipeStudio-0.2.3-osx-x64.zip) |

Trên Windows, chạy bộ cài `.exe`. Trên Mac, giải nén tệp `.zip` rồi mở **Zf Recipe Studio.app**. Cả ba gói đều kèm .NET runtime. [Ghi chú phát hành v0.2.3](https://github.com/tungnv107/nikon-recipes-studio/releases/tag/v0.2.3)

**Lưu ý cho Mac Apple Silicon:** Bản thử nghiệm chưa được Apple công chứng, nên macOS có thể chặn ứng dụng tải từ Internet.

## Máy ảnh tương thích

Cả 353 preset trong thư viện v0.2.3 đều dùng **Flexible Color** (`.NP3` phiên bản `0310`). Để nạp preset từ thẻ nhớ, hãy tra đúng mẫu máy và firmware trong bảng. Danh sách dựa trên tài liệu của Nikon về định dạng mà thân máy đọc được. Dự án đã kiểm tra các tệp xuất bằng phần mềm, chưa thử nạp trên từng thân máy.

| Máy ảnh | Recipe có thể nạp từ thẻ | Tài liệu Nikon |
| --- | --- | --- |
| Z5II, Z5IIC, Z6III, Z50II, Z70, ZR | 353 preset Flexible Color | [Danh sách máy hỗ trợ Flexible Color](https://www.nikonusa.com/content/nx-studio) |
| Zf | 353 preset Flexible Color từ firmware **C 2.00** | [Hướng dẫn firmware Zf](https://onlinemanual.nikonimglib.com/zf/en/adding_cloud_picture_control_368.html) |
| Z8 | 353 preset Flexible Color từ firmware **C 3.00** | [Picture Control trên Z8](https://www.nikonusa.com/learn-and-explore/c/tips-and-techniques/picture-controls-step-by-step) |
| Z9 | 353 preset Flexible Color từ firmware **C 5.30** | [Lịch sử firmware Z9](https://downloadcenter.nikonimglib.com/en/download/fw/607.html) |
| Z5, Z6, Z6II, Z7, Z7II, Z30, Z50, Z fc, D6, D780 | Recipe tự tạo dùng NP3 cơ bản (`0300`) | [Định dạng theo máy ảnh](https://nikonimglib.com/npcu/onlinehelp/en/pc007500.html) · [Các máy EXPEED 6 của Nikon](https://nij.nikon.com/support/faq/products/article?articleNo=000055730) |

**Nếu dùng EXPEED 6**, chọn **+ New**, chọn một trong sáu Picture Control nền (Standard, Neutral, Vivid, Portrait, Landscape hoặc Flat), chỉnh thông số rồi chọn **Export NP3 → Write to memory card…**. Bản v0.2.3 chỉ xuất 353 preset có sẵn dưới dạng Flexible Color, vì vậy các máy EXPEED 6 trong bảng cần dùng recipe tự tạo.

## Giao diện ứng dụng

![Giao diện Zf Recipe Studio trên Windows với recipe Portra ở ô C2, ảnh cà phê xem trước và các điều khiển cân bằng trắng, tương phản, độ bão hòa](docs/images/zf-recipe-studio-v0.2.3-windows.png)

## Tạo recipe và xuất cho Zf

1. Chọn ô C1–C9 ở cột trái. Chọn **Library** để tìm preset theo tên hoặc tác giả. **+ New** tạo một recipe từ Picture Control cơ bản. **Save recipe** lưu công thức vào thư viện cá nhân và ô đang chọn.
2. Chỉnh Contrast, Saturation và WB Shift. Với Flexible Color, **Color Blender / Grading…** cho phép chỉnh tám vùng màu, ba vùng sáng tối, độ nét và các thông số tông màu phù hợp. Khi preset có đường cong tùy chỉnh, app giữ nguyên bảng tra trong file.
3. Chọn **Export NP3 → Save NP3 file…** để lưu file. Chọn **Write to memory card…** và thư mục gốc của thẻ để ghi vào `NIKON/CUSTOMPC/PICCON01.NP3` đến `PICCON99.NP3`. App chọn số trống và đọc lại kết quả. **Write all nine slots to card…** xuất cả bank. Số file trên thẻ và số ô trên thân máy được chọn độc lập.
4. Lắp thẻ vào khe chính của Zf. Vào **Manage Picture Control → Load/save → Copy to camera**, chọn ô đích rồi chọn Picture Control vừa nhập. Với Flexible Color, Zf cần firmware C 2.00 trở lên. **Zf settings card** ghi lại WB, tinh chỉnh WB và Active D-Lighting để đặt riêng trên thân máy. [Nikon Zf](https://onlinemanual.nikonimglib.com/zf/en/adding_cloud_picture_control_364.html) · [Nhập và xuất Picture Control](https://www.nikonimglib.com/nxstdo/onlinehelp/en/copy_custom_picture_controls_50.html)
5. **Scan card** tìm thẻ có thư mục Nikon hoặc cho phép chọn thẻ thủ công. Từ đây có thể sao lưu các file NP3, NP2 và NCP trên thẻ ra ZIP. **Verify files on card…** đối chiếu nội dung NP3 trên thẻ với recipe đang mở.

**Định dạng.** App xuất NP3 phiên bản 0300 cho sáu Picture Control cơ bản. Với Flexible Color 0310, app giữ các record gốc, gồm tone curve, Color Blender, Color Grading và ghi chú tác giả. Có thể nhập file Flexible Color ngoài thư viện. Tên tùy chỉnh khi xuất sang Nikon dùng tối đa 19 ký tự ASCII. JSON giữ nguyên tên Unicode và các thiết lập chụp.

### Giữ thẻ trong Zf khi chuyển recipe

Cả 353 preset đi kèm dùng Flexible Color NP3 (0310), gồm cả Kodak Gold 200. Nikon Remote Module SDK hỗ trợ Zf trên Windows và macOS. Trong thử nghiệm độc lập của FilmBox trên Zf qua USB, máy ghi và đọc lại được Picture Control đơn sắc truyền thống nhưng từ chối ghi lại dữ liệu Flexible Color vừa đọc từ chính ô đó. Hiện chưa xác minh được cách dùng USB để nạp trọn bộ preset của app vào các ô C1–C9. [Danh sách SDK của Nikon](https://sdk.nikonimaging.com/information/en/) · [Thử nghiệm FilmBox trên Zf](https://www.nikonland.it/index.php?/blogs/entry/2497-nikon-filmbox-per-windows-le-pellicole-nikonland-nelle-nostre-fotocamere-nikon/)

Để giữ nguyên thẻ trong máy, có thể dùng Nikon Imaging Cloud qua Wi-Fi trên Zf có firmware hỗ trợ. Trong app chọn **Export NP3 → Save NP3 file…**. Đăng nhập Nikon Imaging Cloud, tạo Imaging Recipe từ file NP3 và chọn gửi đến Zf đã liên kết. Trên máy ảnh, bật kết nối Nikon Imaging Cloud và chọn **Set Picture Control → Add Cloud Picture Control files** để nhận. Việc chọn gửi và nhận diễn ra trong dịch vụ của Nikon và trên thân máy. App không tự gán ô C1–C9 qua đường này. [Nikon Imaging Cloud](https://imagingcloud.nikon.com/) · [Nikon hướng dẫn dùng NP3 riêng](https://www.nikon-asia.com/nikon-imaging-cloud) · [Hướng dẫn trên Zf](https://onlinemanual.nikonimglib.com/zf/en/adding_cloud_picture_control_368.html)

## Thư viện và bộ sưu tập

- Có sẵn 353 file Flexible Color NP3, trong đó chín mẫu được đặt sẵn vào bank. **Library → Sync catalog** kiểm tra bộ sưu tập GitHub và lưu các preset Flexible Color mới vào bộ nhớ cục bộ. Mẫu hiển thị trong Library là ảnh đang mở được xử lý thử. [Bộ preset nguồn tại phiên bản đóng gói](https://github.com/shouryan01/Nikon-Recipes/tree/e3b71fb9f34437fdf7a4ac7a080303003217f9f2)
- Library mặc định gồm 264 preset ban đầu, bộ 81 recipe cộng đồng và 8 recipe từ Picture Control Buddy. Có thể tìm theo tên tác giả, kể cả khi ngoại tuyến. Các bản cá nhân đã nhập trước đây vẫn xuất hiện trong **My library**. [Tác giả và giấy phép của các bộ bổ sung](src/ZfRecipe/PresetCredits/README.md)
- **Collections** cho phép lưu bộ chín ô theo tên, tác giả và ghi chú, nạp lại, sửa thông tin, xóa và trao đổi qua file `.zfpack`. Dùng **Export recipe JSON…** hoặc **Import recipe JSON…** cho một recipe. Dữ liệu cá nhân của bản 0.1 vẫn đọc được.
- **Random C#** thử một preset cho ô hiện tại. **Random 9** chọn chín preset cho cả bank sau khi xác nhận. **Restore previous bank** khôi phục bank trước.
- **Photo → Recipe** đọc recipe nhúng trong JPEG xuất bởi app, hoặc so tên Picture Control trong Nikon MakerNote với thư viện. Khi thiếu kết quả khớp tên, app thử các recipe trên ảnh đang mở và so phân bố màu với ảnh đích. Đây là ước lượng. Hai ảnh cùng cảnh giúp so sánh sát hơn.

## Darkroom

**Darkroom** hoặc **Ctrl/⌘ E** mở các công cụ ảnh. Mở một ảnh, thư mục hoặc kéo thả nhiều file. Dùng dải ảnh và bộ lọc để chọn JPEG/PNG hoặc Nikon NEF. **Before / after** cho phép kéo vạch so sánh trong phạm vi ảnh. **Zoom** mở rộng vùng xem. **HUD** bật hoặc tắt thông số.

Darkroom dùng LibRaw 0.22.3 để giải mã NEF được hỗ trợ và bảng tra màu 33×33×33 cho ảnh lớn. **Export JPEG…** xuất ảnh ở độ phân giải gốc. **Batch** xử lý các ảnh thuộc bộ lọc hiện tại và chọn tên mới nếu trùng. App giữ khối EXIF hợp lệ của JPEG, chuẩn hóa chiều ảnh và bỏ thumbnail cũ. Với NEF, app mang các trường chụp có thể đọc được sang JPEG, gồm model, thời gian, ISO, khẩu độ, tốc độ và tiêu cự. JPEG đầu ra có thêm recipe để mở lại bằng **Photo → Recipe**. Màu Darkroom là mô phỏng SDR của app.

## Kiểm chứng và giới hạn hiện tại

- Đã chạy giao diện Windows, kiểm tra lưu/mở recipe, bank, thanh so sánh, WB, Darkroom và đối chiếu màn hình. Đã giải mã toàn khung một NEF lossless 24,5 MP chụp bằng Nikon Zf, rồi kiểm tra model máy và recipe trong JPEG xuất. Các kiểu nén NEF khác còn tùy hỗ trợ của LibRaw. [File kiểm thử của raw.pixls.us](https://raw.pixls.us/getfile.php/6885/nice/Nikon%20-%20Z%20f%20-%2014bit%2014bit%20compressed%20%283%3A2%29.NEF)
- Đã đối chiếu mọi byte của 353 preset khi xuất nguyên bản, kiểm tra trường chỉnh sửa và dùng hai bộ đọc độc lập để đọc lại NP3 do app xuất. [Bộ đọc NP3 cơ bản](https://github.com/tvgenious89/nikon-pc) · [Bộ đọc Flexible Color](https://github.com/ssssota/nikon-flexible-color-picture-control)
- Bản thử nghiệm Apple Silicon được build trên macOS ARM64. Sau khi giải nén, gói đã qua kiểm tra chữ ký và mở được cửa sổ ứng dụng trên macOS 15.8.3 và 27.0.1 trong GitHub Actions. Bản Intel được build chéo và đã được kiểm tra cấu trúc gói, kiến trúc và quyền chạy. Cả hai bản dùng chữ ký ad-hoc. [Kết quả kiểm thử Apple Silicon](https://github.com/tungnv107/nikon-recipes-studio/actions/runs/51511034370)
- Việc nạp lên Zf thật và nhập vào NX Studio chưa được thử trong môi trường này. Đồng bộ trực tiếp C1–C9 qua USB, phát triển RAW bằng bộ xử lý trong thân máy, và HDR/HEIF còn chưa được triển khai. Luồng Nikon hiện dùng file NP3 và thẻ nhớ.
- Bản cài Velopack hỗ trợ kiểm tra khi mở app, tải bản mới và khởi động lại sau khi xác nhận. Chọn thư mục phát hành tin cậy ở **Updates…** hoặc cấu hình biến `ZFRECIPE_UPDATE_FEED` trỏ tới thư mục phát hành/nguồn HTTPS riêng. Thư mục `dist/updates-win-x64` là kênh Windows cục bộ. Chưa có kênh phát hành công khai hoặc kiểm thử nâng cấp giữa hai phiên bản đã cài.

## Build

Với .NET SDK 8 trở lên, chạy từ thư mục dự án:

```sh
dotnet run --project src/ZfRecipe/ZfRecipe.csproj
dotnet run --project checks/ZfRecipe.Checks.csproj -c Release
```

Để tạo gói, dùng PowerShell 7. Bản này sử dụng rcodesign 0.29.0 cho ZIP macOS, vpk 1.2.161 cho bộ cài và metadata cập nhật.

```powershell
./packaging/build.ps1 -RcCodesign rcodesign -Vpk vpk
```

Có thể bỏ tham số `-Vpk` để chỉ tạo ZIP. Bản cài Velopack macOS cần được đóng gói trên macOS. [Hạn chế build chéo của Velopack](https://docs.velopack.io/packaging/cross-compiling)

## Bản quyền và ghi công

© 2026 Nguyễn Văn Tùng (tungnv107) đối với phần mã nguồn do tác giả phát triển cho Zf Recipe Studio. Đây là dự án cộng đồng độc lập dành cho người dùng Nikon Zf. [Kho mã nguồn](https://github.com/tungnv107/nikon-recipes-studio)

- **Dự án tham khảo.** Ý tưởng và bố cục bàn chỉnh recipe dựa trên **Fuji Recipe Bench** của **outlawcode**. Phần xử lý Picture Control và xuất NP3 được phát triển riêng cho Nikon Zf. [Repo gốc cho macOS](https://github.com/outlawcode/fuji-recipe-bench) · [Repo gốc cho Windows](https://github.com/outlawcode/fuji-recipe-bench-windows)
- **Preset.** Các tác giả giữ quyền đối với preset của mình. Bộ 264 preset ban đầu đến từ kho Nikon-Recipes. Trong 89 preset bổ sung, bộ GR HDF yêu cầu ghi công yunmin311, bộ Filmlike Looks dùng CC BY-SA 4.0, bộ của SweetSourFox dùng CC BY-NC-SA 4.0 kèm ngoại lệ cho nhiếp ảnh và chỉnh màu thương mại, còn Picture Control Buddy dùng MIT. [Nguồn 264 preset](https://github.com/shouryan01/Nikon-Recipes/tree/e3b71fb9f34437fdf7a4ac7a080303003217f9f2) · [Tác giả và điều khoản của các bộ bổ sung](src/ZfRecipe/PresetCredits/README.md)
- **Ảnh mẫu.** Ảnh tách cà phê trong ảnh chụp giao diện do Rachel Michetti chụp tại Pikolo Espresso Bar và phát hành theo CC0. Ảnh sân ga Chicago do Jack Delano chụp, thuộc bộ sưu tập FSA/OWI của Library of Congress. [Ảnh cà phê](https://scikit-image.org/docs/stable/api/skimage.data.html#skimage.data.coffee) · [Ảnh Chicago](https://www.loc.gov/item/2017878036/)
- **Giải mã NEF.** Ứng dụng sử dụng LibRaw của LibRaw LLC. Thư viện được cung cấp theo LGPL 2.1 hoặc CDDL 1.0. [Thông báo bản quyền LibRaw](src/ZfRecipe/Native/licenses/COPYRIGHT) · [LGPL 2.1](src/ZfRecipe/Native/licenses/LICENSE.LGPL) · [CDDL 1.0](src/ZfRecipe/Native/licenses/LICENSE.CDDL)
