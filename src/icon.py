from PIL import Image,ImageDraw
im=Image.new('RGBA',(256,256))
d=ImageDraw.Draw(im)
d.rounded_rectangle((6,6,250,250),56,fill='#102f46')
d.rounded_rectangle((40,65,216,191),17,fill='#5fe1be')
d.line([(39,75),(128,139),(217,75)],fill='#102f46',width=13,joint='curve')
d.ellipse((159,139,235,215),fill='#102f46')
d.ellipse((172,152,222,202),fill='#f8fffd')
im.save('src/mail.ico',sizes=[(i,i) for i in [16,24,32,48,64,128,256]])
