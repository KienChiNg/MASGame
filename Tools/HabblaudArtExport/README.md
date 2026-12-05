# Xuất pixel-art Habblaud cho Unity

```sh
git clone --depth 1 https://github.com/marmottajr/habblaud.git <HAB>
npx -y esbuild@0.24.2 export-art.ts --bundle --platform=node --format=esm --outfile=export-art.mjs --alias:@art=<HAB>/client/src/art
node export-art.mjs <OUT>
```
Sau đó chép `<OUT>/*` vào `Assets/Art/Habblaud/`, chạy lại bước tạo `_pivots.json`
(gộp `Furniture/_furniture.json` + `Icons/_icons.json` thành `{items:[{path,w,h,ax,ay}]}`),
rồi trong Unity chọn menu **MASGame > Art > Reimport Habblaud Art**.
